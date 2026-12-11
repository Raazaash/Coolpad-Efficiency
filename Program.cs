using CoolpadEfficiency.Monitoring;
using CoolpadEfficiency.Ui;

namespace CoolpadEfficiency;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Any(a => a.Equals("--acpi", StringComparison.OrdinalIgnoreCase)))
        {
            RunAcpiProbe();
            return;
        }

        if (args.Any(a => a.Equals("--diag", StringComparison.OrdinalIgnoreCase)))
        {
            RunDiagnostics();
            return;
        }

        // A second instance would fight the first one over the kernel driver.
        using Mutex mutex = new(initiallyOwned: true, @"Local\CoolpadEfficiency.SingleInstance", out bool isFirstInstance);

        if (!isFirstInstance)
        {
            return;
        }

        ApplicationConfiguration.Initialize();

        using TrayApplicationContext context = new();
        Application.Run(context);
    }

    /// <summary>
    /// Queries thermal zones only. This never opens the Computer object, so no kernel driver is
    /// extracted and no antivirus detection is triggered.
    /// </summary>
    private static void RunAcpiProbe()
    {
        using AcpiThermalReader reader = new();
        IReadOnlyList<SensorReading> zones = reader.Read();

        string message = zones.Count == 0
            ? "No ACPI thermal zones are exposed by this firmware."
            : string.Join(Environment.NewLine, zones.Select(z => $"{z.Name}: {z.Value:0.#} °C"));

        MessageBox.Show(message, "Coolpad Efficiency - thermal zones", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void RunDiagnostics()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "sensor-dump.txt");

        try
        {
            SensorDiagnostics.Run(path);
            MessageBox.Show($"Sensor dump written to:\n{path}", "Coolpad Efficiency", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "Coolpad Efficiency", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
