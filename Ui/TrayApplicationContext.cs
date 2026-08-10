using CoolpadEfficiency.Monitoring;

namespace CoolpadEfficiency.Ui;

internal sealed class TrayApplicationContext : ApplicationContext
{
    /// <summary>
    /// Clicking the tray icon while the popup is open deactivates the popup first, so the
    /// click would immediately reopen what the user meant to close. Clicks arriving within
    /// this window of a hide are treated as the closing click.
    /// </summary>
    private const long ReopenSuppressionMs = 250;

    private readonly HardwareMonitor _monitor;
    private readonly SensorPopupForm _popup;
    private readonly TrayIconRenderer _iconRenderer = new();
    private readonly NotifyIcon _notifyIcon;
    private bool _disposed;

    public TrayApplicationContext()
    {
        _popup = new SensorPopupForm();

        // Force handle creation so background snapshots have a target to marshal onto.
        _ = _popup.Handle;

        ContextMenuStrip menu = new();
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _notifyIcon = new NotifyIcon
        {
            Icon = _iconRenderer.Render(null),
            Text = "Coolpad Efficiency",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.MouseClick += OnTrayMouseClick;

        _monitor = new HardwareMonitor(TimeSpan.FromMilliseconds(2000));
        _monitor.SnapshotUpdated += OnSnapshotUpdated;
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if (_popup.Visible)
        {
            _popup.HidePopup();
            return;
        }

        if (Environment.TickCount64 - _popup.LastHiddenTicks < ReopenSuppressionMs)
        {
            return;
        }

        _popup.ShowNearTray(_monitor.Current);
    }

    private void OnSnapshotUpdated(MonitorSnapshot snapshot)
    {
        if (_disposed || !_popup.IsHandleCreated)
        {
            return;
        }

        try
        {
            _popup.BeginInvoke(() => ApplySnapshot(snapshot));
        }
        catch (ObjectDisposedException)
        {
            // The UI went away between the check above and the marshalling call.
        }
    }

    private void ApplySnapshot(MonitorSnapshot snapshot)
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.Icon = _iconRenderer.Render(snapshot.PrimaryTemperature);
        _notifyIcon.Text = BuildTooltip(snapshot);

        if (_popup.Visible)
        {
            _popup.Render(snapshot);
        }
    }

    /// <summary>
    /// The balloon tooltip is capped at 63 characters by Windows, so it carries only the
    /// headline value. The full sensor list lives in the popup.
    /// </summary>
    private static string BuildTooltip(MonitorSnapshot snapshot)
    {
        if (snapshot.PrimaryTemperature is null)
        {
            return "Coolpad Efficiency";
        }

        return $"CPU {snapshot.PrimaryTemperature.Value:0} °C";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;

            _monitor.SnapshotUpdated -= OnSnapshotUpdated;
            _monitor.Dispose();

            _notifyIcon.Visible = false;
            _notifyIcon.ContextMenuStrip?.Dispose();
            _notifyIcon.Dispose();
            _iconRenderer.Dispose();
            _popup.Dispose();
        }

        base.Dispose(disposing);
    }
}
