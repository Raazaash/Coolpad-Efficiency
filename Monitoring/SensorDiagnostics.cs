using System.Text;
using LibreHardwareMonitor.Hardware;

namespace CoolpadEfficiency.Monitoring;

/// <summary>
/// Dumps every hardware node and sensor the library can see, unfiltered, plus the library's
/// own report which records kernel driver load failures. Used to tell "the filter hid it"
/// apart from "the driver never loaded".
/// </summary>
internal static class SensorDiagnostics
{
    public static string Run(string outputPath)
    {
        StringBuilder builder = new();
        builder.AppendLine("Coolpad Efficiency sensor dump");
        builder.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"Elevated : {IsElevated()}");
        builder.AppendLine();

        Computer computer = new()
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = true,
            IsMemoryEnabled = true,
            IsStorageEnabled = true,
            IsBatteryEnabled = true
        };

        try
        {
            computer.Open();
            computer.Accept(new UpdateVisitor());

            builder.AppendLine("=== VISIBLE HARDWARE ===");

            foreach (IHardware hardware in computer.Hardware)
            {
                AppendHardware(builder, hardware, 0);
            }

            builder.AppendLine();
            builder.AppendLine("=== ACPI THERMAL ZONES (no driver required) ===");

            using (AcpiThermalReader thermal = new())
            {
                IReadOnlyList<SensorReading> zones = thermal.Read();

                if (zones.Count == 0)
                {
                    builder.AppendLine("  none reported");
                }

                foreach (SensorReading zone in zones)
                {
                    builder.AppendLine($"  {zone.Name,-28} {zone.Value:0.##} C   ({zone.Key})");
                }
            }

            builder.AppendLine();
            builder.AppendLine("=== LIBRARY REPORT ===");
            builder.AppendLine(computer.GetReport());
        }
        catch (Exception ex)
        {
            builder.AppendLine("Open or update failed:");
            builder.AppendLine(ex.ToString());
        }
        finally
        {
            computer.Close();
        }

        File.WriteAllText(outputPath, builder.ToString());
        return outputPath;
    }

    private static void AppendHardware(StringBuilder builder, IHardware hardware, int depth)
    {
        string indent = new(' ', depth * 2);
        builder.AppendLine($"{indent}[{hardware.HardwareType}] {hardware.Name}");

        foreach (ISensor sensor in hardware.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Name))
        {
            string value = sensor.Value?.ToString("0.##") ?? "null";
            builder.AppendLine($"{indent}  {sensor.SensorType,-12} {sensor.Name,-28} {value}");
        }

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            AppendHardware(builder, subHardware, depth + 1);
        }
    }

    private static bool IsElevated()
    {
        using System.Security.Principal.WindowsIdentity identity =
            System.Security.Principal.WindowsIdentity.GetCurrent();

        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
}
