using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace CoolpadEfficiency.Ui;

/// <summary>
/// Draws the current temperature straight onto the tray icon so the value is readable
/// without opening the popup.
/// </summary>
internal sealed partial class TrayIconRenderer : IDisposable
{
    private readonly int _size = Math.Max(16, SystemInformation.SmallIconSize.Width);
    private Icon? _current;

    public Icon Render(float? temperature)
    {
        using Bitmap bitmap = new(_size, _size);

        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            string text = temperature is null ? "--" : Math.Clamp((int)MathF.Round(temperature.Value), 0, 99).ToString();

            using SolidBrush brush = new(Palette.ForTemperature(temperature));
            using Font font = new("Segoe UI", _size * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel);
            using StringFormat format = new()
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            graphics.DrawString(text, font, brush, new RectangleF(0, 0, _size, _size), format);
        }

        IntPtr handle = bitmap.GetHicon();

        try
        {
            // Clone so the icon survives DestroyIcon on the raw handle below.
            Icon icon = (Icon)Icon.FromHandle(handle).Clone();
            ReplaceCurrent(icon);
            return icon;
        }
        finally
        {
            // GetHicon allocates a GDI handle per call; without this the app leaks one every tick.
            DestroyIcon(handle);
        }
    }

    private void ReplaceCurrent(Icon icon)
    {
        Icon? previous = _current;
        _current = icon;
        previous?.Dispose();
    }

    public void Dispose() => ReplaceCurrent(null!);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);
}
