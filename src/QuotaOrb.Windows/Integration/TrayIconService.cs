using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace QuotaOrb.Windows.Integration;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _startupItem;
    private readonly Forms.NotifyIcon _icon;
    private bool _disposed;

    public TrayIconService(bool startupEnabled)
    {
        var refreshItem = new Forms.ToolStripMenuItem("立即刷新");
        _startupItem = new Forms.ToolStripMenuItem("开机启动")
        {
            Checked = startupEnabled,
            CheckOnClick = false
        };
        var settingsItem = new Forms.ToolStripMenuItem("设置");
        var exitItem = new Forms.ToolStripMenuItem("退出");

        refreshItem.Click += (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty);
        _startupItem.Click += (_, _) =>
            StartupToggleRequested?.Invoke(this, !_startupItem.Checked);
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            refreshItem,
            _startupItem,
            settingsItem,
            exitItem
        });

        _icon = new Forms.NotifyIcon
        {
            ContextMenuStrip = _menu,
            Icon = Drawing.SystemIcons.Information,
            Text = "Codex 配额悬浮球",
            Visible = true
        };
        _icon.DoubleClick += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? RefreshRequested;

    public event EventHandler<bool>? StartupToggleRequested;

    public event EventHandler? SettingsRequested;

    public event EventHandler? ExitRequested;

    public void SetStartupEnabled(bool enabled) => _startupItem.Checked = enabled;

    public void SetTooltip(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _icon.Text = text.Length <= 63 ? text : text[..63];
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _disposed = true;
    }
}
