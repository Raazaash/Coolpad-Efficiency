using CoolpadEfficiency.Monitoring;

namespace CoolpadEfficiency.Ui;

/// <summary>
/// Borderless, auto-sizing panel shown next to the tray icon. It renders from the cached
/// snapshot, so opening it never waits on a sensor read.
/// </summary>
internal sealed class SensorPopupForm : Form
{
    private readonly TableLayoutPanel _layout;
    private readonly Dictionary<string, Label> _valueLabels = [];
    private readonly Font _headingFont;
    private readonly Font _rowFont;
    private string _layoutSignature = string.Empty;

    public SensorPopupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Palette.Background;
        Padding = new Padding(14, 12, 14, 12);
        KeyPreview = true;
        DoubleBuffered = true;
        Opacity = 0.97d;

        _headingFont = new Font("Segoe UI Semibold", 9f);
        _rowFont = new Font("Segoe UI", 9f);

        _layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };

        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Controls.Add(_layout);
    }

    /// <summary>Timestamp of the last hide, used to swallow the tray click that caused it.</summary>
    public long LastHiddenTicks { get; private set; }

    protected override bool ShowWithoutActivation => false;

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        HidePopup();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode == Keys.Escape)
        {
            HidePopup();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        using Pen pen = new(Palette.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    public void ShowNearTray(MonitorSnapshot snapshot)
    {
        Render(snapshot);

        Rectangle workingArea = Screen.GetWorkingArea(Cursor.Position);
        Point cursor = Cursor.Position;
        const int margin = 8;

        // The taskbar is not necessarily at the bottom, so anchor to the working area edge
        // nearest the click instead of assuming a bottom-right tray.
        int x = Math.Clamp(cursor.X - (Width / 2), workingArea.Left + margin, workingArea.Right - Width - margin);
        int y = cursor.Y > workingArea.Top + (workingArea.Height / 2)
            ? workingArea.Bottom - Height - margin
            : workingArea.Top + margin;

        Location = new Point(x, y);
        Show();
        Activate();
    }

    public void HidePopup()
    {
        if (!Visible)
        {
            return;
        }

        LastHiddenTicks = Environment.TickCount64;
        Hide();
    }

    public void Render(MonitorSnapshot snapshot)
    {
        if (snapshot.Error is not null && snapshot.Groups.Count == 0)
        {
            RenderMessage(snapshot.Error);
            return;
        }

        if (snapshot.Groups.Count == 0)
        {
            RenderMessage("Reading sensors...");
            return;
        }

        string signature = BuildSignature(snapshot);

        if (signature != _layoutSignature)
        {
            Rebuild(snapshot, signature);
            return;
        }

        foreach (HardwareReadings group in snapshot.Groups)
        {
            foreach (SensorReading reading in group.Readings)
            {
                if (_valueLabels.TryGetValue(reading.Key, out Label? label))
                {
                    ApplyValue(label, reading);
                }
            }
        }
    }

    private void RenderMessage(string message)
    {
        if (_layoutSignature == message)
        {
            return;
        }

        _layoutSignature = message;
        ResetLayout();

        Label label = CreateLabel(message, _rowFont, Palette.Muted);
        _layout.Controls.Add(label, 0, 0);
        _layout.SetColumnSpan(label, 2);
        _layout.ResumeLayout(true);
    }

    private void Rebuild(MonitorSnapshot snapshot, string signature)
    {
        _layoutSignature = signature;
        ResetLayout();

        int row = 0;

        foreach (HardwareReadings group in snapshot.Groups)
        {
            Label heading = CreateLabel(group.Name, _headingFont, Palette.Heading);
            heading.Margin = new Padding(0, row == 0 ? 0 : 10, 0, 3);
            _layout.Controls.Add(heading, 0, row);
            _layout.SetColumnSpan(heading, 2);
            row++;

            foreach (SensorReading reading in group.Readings)
            {
                Label name = CreateLabel(reading.Name, _rowFont, Palette.Label);
                name.Margin = new Padding(10, 1, 24, 1);

                Label value = CreateLabel(string.Empty, _rowFont, Palette.Label);
                value.Margin = new Padding(0, 1, 0, 1);
                value.TextAlign = ContentAlignment.MiddleRight;
                value.Dock = DockStyle.Right;
                ApplyValue(value, reading);

                _layout.Controls.Add(name, 0, row);
                _layout.Controls.Add(value, 1, row);
                _valueLabels[reading.Key] = value;
                row++;
            }
        }

        if (snapshot.Error is not null)
        {
            Label note = CreateLabel(snapshot.Error, _rowFont, Palette.Muted);
            note.Margin = new Padding(0, 10, 0, 0);
            _layout.Controls.Add(note, 0, row);
            _layout.SetColumnSpan(note, 2);
        }

        _layout.ResumeLayout(true);
    }

    private void ResetLayout()
    {
        _layout.SuspendLayout();

        foreach (Control control in _layout.Controls.Cast<Control>().ToList())
        {
            _layout.Controls.Remove(control);
            control.Dispose();
        }

        _layout.RowStyles.Clear();
        _valueLabels.Clear();
    }

    private static void ApplyValue(Label label, SensorReading reading)
    {
        if (reading.Kind == ReadingKind.Temperature)
        {
            label.Text = $"{reading.Value:0} °C";
            label.ForeColor = Palette.ForTemperature(reading.Value);
        }
        else
        {
            label.Text = $"{reading.Value:0} RPM";
            label.ForeColor = Palette.Fan;
        }
    }

    private static Label CreateLabel(string text, Font font, Color color) => new()
    {
        Text = text,
        Font = font,
        ForeColor = color,
        AutoSize = true,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 1, 0, 1)
    };

    private static string BuildSignature(MonitorSnapshot snapshot)
    {
        return string.Join(
            '|',
            snapshot.Groups.Select(g => $"{g.Name}:{string.Join(',', g.Readings.Select(r => r.Key))}")) +
            $"#{snapshot.Error}";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headingFont.Dispose();
            _rowFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
