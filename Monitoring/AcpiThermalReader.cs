using System.Management;

namespace CoolpadEfficiency.Monitoring;

/// <summary>
/// Reads ACPI thermal zones over WMI. This is the only temperature source that needs no
/// kernel driver, so it still works when the Microsoft vulnerable driver blocklist prevents
/// LibreHardwareMonitor from loading its ring 0 driver. Not every firmware implements the
/// class, and a zone is a board region rather than the CPU die, so it is a fallback only.
/// </summary>
internal sealed class AcpiThermalReader : IDisposable
{
    private const string Namespace = @"root\WMI";
    private const string Query = "SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature";

    private ManagementObjectSearcher? _searcher;
    private bool _unavailable;

    public IReadOnlyList<SensorReading> Read()
    {
        if (_unavailable)
        {
            return [];
        }

        try
        {
            _searcher ??= new ManagementObjectSearcher(Namespace, Query);

            List<SensorReading> readings = [];

            using ManagementObjectCollection results = _searcher.Get();

            foreach (ManagementBaseObject item in results)
            {
                using (item)
                {
                    if (item["CurrentTemperature"] is not uint deciKelvin)
                    {
                        continue;
                    }

                    // The class reports tenths of a Kelvin.
                    float celsius = (deciKelvin / 10f) - 273.15f;

                    if (celsius is <= 0f or > 150f)
                    {
                        continue;
                    }

                    string instance = item["InstanceName"] as string ?? "Thermal zone";
                    readings.Add(new SensorReading(instance, ShortenInstanceName(instance), celsius, ReadingKind.Temperature));
                }
            }

            if (readings.Count == 0)
            {
                _unavailable = true;
            }

            return readings;
        }
        catch (ManagementException)
        {
            // Firmware does not expose the class; stop retrying every tick.
            _unavailable = true;
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            _unavailable = true;
            return [];
        }
    }

    private static string ShortenInstanceName(string instanceName)
    {
        int separator = instanceName.LastIndexOf('\\');
        string tail = separator >= 0 ? instanceName[(separator + 1)..] : instanceName;

        return tail.EndsWith("_0", StringComparison.Ordinal) ? tail[..^2] : tail;
    }

    public void Dispose() => _searcher?.Dispose();
}
