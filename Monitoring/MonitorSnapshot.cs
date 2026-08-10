namespace CoolpadEfficiency.Monitoring;

internal enum ReadingKind
{
    Temperature,
    Fan
}

internal sealed record SensorReading(string Key, string Name, float Value, ReadingKind Kind);

internal sealed record HardwareReadings(string Name, IReadOnlyList<SensorReading> Readings);

/// <summary>
/// Immutable result of one polling pass, handed from the polling thread to the UI thread.
/// </summary>
internal sealed record MonitorSnapshot(
    IReadOnlyList<HardwareReadings> Groups,
    float? PrimaryTemperature,
    string? Error)
{
    public static MonitorSnapshot Empty { get; } = new([], null, null);
}
