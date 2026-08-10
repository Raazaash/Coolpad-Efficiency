namespace CoolpadEfficiency.Ui;

internal static class Palette
{
    public static readonly Color Background = Color.FromArgb(28, 28, 30);
    public static readonly Color Border = Color.FromArgb(70, 70, 74);
    public static readonly Color Heading = Color.FromArgb(150, 200, 255);
    public static readonly Color Label = Color.FromArgb(205, 205, 210);
    public static readonly Color Fan = Color.FromArgb(140, 200, 240);
    public static readonly Color Muted = Color.FromArgb(140, 140, 145);

    private static readonly Color Cool = Color.FromArgb(120, 220, 140);
    private static readonly Color Warm = Color.FromArgb(240, 200, 100);
    private static readonly Color Hot = Color.FromArgb(240, 110, 110);

    public static Color ForTemperature(float? celsius) => celsius switch
    {
        null => Muted,
        < 60f => Cool,
        < 80f => Warm,
        _ => Hot
    };
}
