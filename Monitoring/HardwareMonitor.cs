using LibreHardwareMonitor.Hardware;

namespace CoolpadEfficiency.Monitoring;

/// <summary>
/// Owns the single <see cref="Computer"/> instance and polls it on a dedicated background
/// task. A full sweep with the motherboard and controller providers enabled talks to the
/// embedded controller over the LPC bus and can cost a few hundred milliseconds, so it must
/// never run on the UI thread.
/// </summary>
internal sealed class HardwareMonitor : IDisposable
{
    private static readonly string[] CpuTemperaturePreference =
    [
        "CPU Package",
        "Core (Tctl/Tdie)",
        "Core (Tdie)",
        "Core Max",
        "CPU Cores",
        "Core Average"
    ];

    private static readonly string[] GpuTemperaturePreference =
    [
        "GPU Core",
        "GPU Temperature",
        "GPU Hot Spot",
        "GPU Junction"
    ];

    private readonly TimeSpan _interval;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly UpdateVisitor _visitor = new();
    private readonly AcpiThermalReader _acpiThermal = new();
    private readonly Task _pollingTask;

    public HardwareMonitor(TimeSpan interval)
    {
        _interval = interval;
        _pollingTask = Task.Run(() => PollLoopAsync(_cancellation.Token));
    }

    /// <summary>Raised on the polling thread. Handlers must marshal to the UI thread themselves.</summary>
    public event Action<MonitorSnapshot>? SnapshotUpdated;

    public MonitorSnapshot Current { get; private set; } = MonitorSnapshot.Empty;

    private async Task PollLoopAsync(CancellationToken token)
    {
        Computer computer = new()
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = true
        };

        try
        {
            computer.Open();
        }
        catch (Exception ex)
        {
            Publish(new MonitorSnapshot([], null, $"Sensor access failed: {ex.Message}"));
            return;
        }

        try
        {
            using PeriodicTimer timer = new(_interval);

            do
            {
                try
                {
                    computer.Accept(_visitor);
                    Publish(BuildSnapshot(computer));
                }
                catch (Exception ex)
                {
                    Publish(new MonitorSnapshot(Current.Groups, Current.PrimaryTemperature, ex.Message));
                }
            }
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown path.
        }
        finally
        {
            // Closing releases the kernel driver; skipping it leaves the driver service locked.
            computer.Close();
            _acpiThermal.Dispose();
        }
    }

    private void Publish(MonitorSnapshot snapshot)
    {
        Current = snapshot;
        SnapshotUpdated?.Invoke(snapshot);
    }

    private MonitorSnapshot BuildSnapshot(Computer computer)
    {
        List<HardwareReadings> groups = [];
        float? primaryTemperature = null;
        bool anyFan = false;

        foreach (IHardware hardware in computer.Hardware)
        {
            List<ISensor> sensors = [];
            CollectSensors(hardware, sensors);

            List<SensorReading> readings = [];
            SensorReading? temperature = SelectTemperature(hardware.HardwareType, sensors);

            if (temperature is not null)
            {
                readings.Add(temperature);

                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    primaryTemperature = temperature.Value;
                }
            }

            List<SensorReading> fans = SelectFans(sensors).ToList();
            anyFan |= fans.Count > 0;
            readings.AddRange(fans);

            if (readings.Count > 0)
            {
                groups.Add(new HardwareReadings(hardware.Name, readings));
            }
        }

        // Ring 0 access supplies CPU package temperature and every fan tachometer. Losing both
        // at once means the driver did not load, which on current Windows builds is normally the
        // vulnerable driver blocklist rather than a hardware limitation.
        bool ringZeroMissing = primaryTemperature is null && !anyFan;

        if (primaryTemperature is null)
        {
            IReadOnlyList<SensorReading> zones = _acpiThermal.Read();

            if (zones.Count > 0)
            {
                groups.Insert(0, new HardwareReadings("ACPI thermal zones", zones));
                primaryTemperature = zones.Max(z => z.Value);
            }
        }

        string? error = ringZeroMissing
            ? "Kernel driver blocked: CPU and fan sensors unavailable."
            : null;

        return new MonitorSnapshot(groups, primaryTemperature, error);
    }

    private static void CollectSensors(IHardware hardware, List<ISensor> target)
    {
        target.AddRange(hardware.Sensors);

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            CollectSensors(subHardware, target);
        }
    }

    /// <summary>
    /// Picks one representative temperature per device. Vendor naming differs (Intel reports
    /// "CPU Package", AMD reports "Core (Tctl/Tdie)"), so a preference list is tried first and
    /// the hottest readable sensor is used as a fallback. Motherboard and controller devices
    /// are skipped entirely because their SuperIO channels are mostly unlabelled dummies.
    /// </summary>
    private static SensorReading? SelectTemperature(HardwareType hardwareType, List<ISensor> sensors)
    {
        string[]? preference = hardwareType switch
        {
            HardwareType.Cpu => CpuTemperaturePreference,
            HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => GpuTemperaturePreference,
            _ => null
        };

        if (preference is null)
        {
            return null;
        }

        List<ISensor> candidates = sensors
            .Where(s => s.SensorType == SensorType.Temperature && s.Value is > 0f and < 150f)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        foreach (string name in preference)
        {
            ISensor? match = candidates.FirstOrDefault(
                s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                return ToReading(match, ReadingKind.Temperature);
            }
        }

        ISensor hottest = candidates.MaxBy(s => s.Value!.Value)!;
        return ToReading(hottest, ReadingKind.Temperature);
    }

    /// <summary>
    /// A stopped or unpopulated header still reports a Fan sensor at 0 RPM, so those are dropped.
    /// </summary>
    private static IEnumerable<SensorReading> SelectFans(List<ISensor> sensors)
    {
        return sensors
            .Where(s => s.SensorType == SensorType.Fan && s.Value is > 0f)
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => ToReading(s, ReadingKind.Fan));
    }

    private static SensorReading ToReading(ISensor sensor, ReadingKind kind)
    {
        return new SensorReading(sensor.Identifier.ToString(), sensor.Name, sensor.Value!.Value, kind);
    }

    public void Dispose()
    {
        _cancellation.Cancel();

        try
        {
            _pollingTask.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // Cancellation surfaces here; the finally block in the loop already closed the driver.
        }

        _cancellation.Dispose();
    }
}
