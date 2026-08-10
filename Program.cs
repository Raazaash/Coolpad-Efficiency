using CoolpadEfficiency.Monitoring;
using CoolpadEfficiency.Ui;

namespace CoolpadEfficiency;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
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
