using System.Windows.Media;
using System.Windows.Threading;
using QuotaOrb.Core.Domain;
using QuotaOrb.Core.Providers.Balance;
using QuotaOrb.Core.Providers.Codex;
using QuotaOrb.Core.Providers.Detection;
using QuotaOrb.Core.Refresh;
using QuotaOrb.Core.Settings;
using QuotaOrb.Windows.Integration;
using QuotaOrb.Windows.ViewModels;
using QuotaOrb.Windows.Windows;

namespace QuotaOrb.Windows;

public partial class App : System.Windows.Application
{
    private readonly SingleInstanceService _singleInstance = new();
    private JsonSettingsStore? _settingsStore;
    private AppSettings _settings = new();
    private StartupRegistrationService? _startupRegistration;
    private QuotaStateService? _quotaState;
    private SafeBalanceHttpClient? _balanceHttpClient;
    private OrbViewModel? _viewModel;
    private FloatingOrbWindow? _orbWindow;
    private DetailFlyoutWindow? _detailWindow;
    private SettingsWindow? _settingsWindow;
    private FullscreenMonitor? _fullscreenMonitor;
    private TrayIconService? _trayIcon;
    private bool _isFullscreen;
    private int _cleanupStarted;

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!_singleInstance.TryAcquire())
        {
            Shutdown(0);
            return;
        }

        try
        {
            await InitializeApplicationAsync().ConfigureAwait(true);
        }
        catch (Exception)
        {
            if (_viewModel is not null && _orbWindow is not null)
            {
                ShowUiError("startup", "Quota Orb 启动失败，请检查本机环境后重试。");
                if (!_orbWindow.IsVisible)
                {
                    _orbWindow.Show();
                }
            }
            else
            {
                await CleanupAsync().ConfigureAwait(true);
                Shutdown(-1);
            }
        }
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        if (Volatile.Read(ref _cleanupStarted) == 0)
        {
            CleanupAsync().GetAwaiter().GetResult();
        }

        base.OnExit(e);
    }

    private async Task InitializeApplicationAsync()
    {
        _settingsStore = new JsonSettingsStore();
        _settings = await _settingsStore.LoadAsync().ConfigureAwait(true);

        _viewModel = new OrbViewModel(dispatcher: Dispatcher);
        _viewModel.ApplySettings(_settings);
        _balanceHttpClient = new SafeBalanceHttpClient();
        var activeProviderDetector = new ActiveProviderDetector(
            ccSwitch: new CcSwitchSqliteDataSource());
        var balanceProviders = new Dictionary<string, IBalanceProvider>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["deepseek"] = new DeepSeekBalanceProvider(_balanceHttpClient),
            ["openrouter"] = new OpenRouterBalanceProvider(_balanceHttpClient)
        };
        _quotaState = new QuotaStateService(
            CodexQuotaProvider.CreateDefault(),
            activeProviderDetector,
            balanceProviders);
        _quotaState.StateChanged += OnQuotaStateChanged;

        _detailWindow = new DetailFlyoutWindow(_viewModel);
        _orbWindow = new FloatingOrbWindow(_viewModel);
        _orbWindow.AttachDetailWindow(_detailWindow);
        _orbWindow.SetStartupEnabled(_settings.StartWithWindows);
        _orbWindow.PositionCommitted += OnPositionCommitted;
        _orbWindow.RefreshRequested += OnRefreshRequested;
        _orbWindow.StartupToggleRequested += OnStartupToggleRequested;
        _orbWindow.SettingsRequested += OnSettingsRequested;
        _orbWindow.ExitRequested += OnExitRequested;

        ApplyInitialPosition(_orbWindow, _settings);
        MainWindow = _orbWindow;
        _viewModel.Apply(_quotaState.Current);
        _orbWindow.Show();
        ClampInitialPosition();

        var executablePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("The application executable path is unavailable.");
        _startupRegistration = new StartupRegistrationService(executablePath);

        Exception? startupError = null;
        try
        {
            _startupRegistration.SetEnabled(_settings.StartWithWindows);
        }
        catch (Exception exception)
        {
            startupError = exception;
        }

        _trayIcon = new TrayIconService(_settings.StartWithWindows);
        _trayIcon.RefreshRequested += OnRefreshRequested;
        _trayIcon.StartupToggleRequested += OnStartupToggleRequested;
        _trayIcon.SettingsRequested += OnSettingsRequested;
        _trayIcon.ExitRequested += OnExitRequested;

        _fullscreenMonitor = new FullscreenMonitor(Dispatcher);
        _fullscreenMonitor.FullscreenChanged += OnFullscreenChanged;
        _fullscreenMonitor.Start();

        await _quotaState.StartAsync().ConfigureAwait(true);

        if (startupError is not null)
        {
            ShowUiError("startup", "开机启动设置未能写入当前用户配置。");
        }
    }

    private static void ApplyInitialPosition(FloatingOrbWindow window, AppSettings settings)
    {
        if (settings.Left is not null && settings.Top is not null)
        {
            window.Left = settings.Left.Value;
            window.Top = settings.Top.Value;
            return;
        }

        var work = System.Windows.SystemParameters.WorkArea;
        window.Left = work.Right - 84 - 12;
        window.Top = work.Top + Math.Max(12, (work.Height - 84) / 3d);
    }

    private void ClampInitialPosition()
    {
        if (_orbWindow is null)
        {
            return;
        }

        var clamped = WindowPlacementService.ClampAndSnapForWindow(
            _orbWindow,
            new LogicalPoint(_orbWindow.Left, _orbWindow.Top),
            new LogicalSize(84, 84),
            snapDistance: 12);
        _orbWindow.Left = clamped.X;
        _orbWindow.Top = clamped.Y;
    }

    private void OnQuotaStateChanged(object? sender, QuotaViewState state)
    {
        if (Dispatcher.HasShutdownStarted || Volatile.Read(ref _cleanupStarted) != 0)
        {
            return;
        }

        _ = Dispatcher.InvokeAsync(() =>
        {
            _viewModel?.Apply(state);
            _trayIcon?.SetTooltip(FormatTooltip(state));
        }, DispatcherPriority.DataBind);
    }

    private static string FormatTooltip(QuotaViewState state)
    {
        var source = string.IsNullOrWhiteSpace(state.SourceName)
            ? "Codex"
            : state.SourceName;

        if (!string.IsNullOrWhiteSpace(state.UnsupportedReason))
        {
            return $"{source}：余额查询暂不支持";
        }

        if (state.Balance is { } balance)
        {
            var value = balance.Amounts.FirstOrDefault();
            var balanceText = value is null
                ? balance.Kind == BalanceKind.ApiKeyLimitRemaining
                    ? "密钥未设置额度上限"
                    : "余额暂不可用"
                : $"{value.Amount:0.00} {value.Currency.ToUpperInvariant()}";
            return state.IsStale
                ? $"{source}：{balanceText}（数据已过期）"
                : $"{source}：{balanceText}";
        }

        return state.IsStale
            ? $"Codex 剩余 {state.DisplayPercent}%（数据已过期）"
            : state.Risk switch
            {
                QuotaRisk.Error => "Codex 配额读取失败",
                QuotaRisk.Loading => "Codex 配额加载中",
                _ => $"Codex 剩余 {state.DisplayPercent}%"
            };
    }

    private async void OnPositionCommitted(object? sender, LogicalPoint position)
    {
        try
        {
            _settings = _settings with
            {
                Left = position.X,
                Top = position.Y,
                MonitorDeviceName = GetCurrentMonitorDeviceName(position)
            };
            if (_settingsStore is not null)
            {
                await _settingsStore.SaveAsync(_settings).ConfigureAwait(true);
            }
        }
        catch (Exception)
        {
            ShowUiError("settings", "悬浮球位置未能保存。");
        }
    }

    private string? GetCurrentMonitorDeviceName(LogicalPoint position)
    {
        if (_orbWindow is null)
        {
            return null;
        }

        var dpi = VisualTreeHelper.GetDpi(_orbWindow);
        var devicePoint = new System.Drawing.Point(
            checked((int)Math.Round(position.X * dpi.DpiScaleX)),
            checked((int)Math.Round(position.Y * dpi.DpiScaleY)));
        return System.Windows.Forms.Screen.FromPoint(devicePoint).DeviceName;
    }

    private async void OnRefreshRequested(object? sender, EventArgs e)
    {
        try
        {
            if (_quotaState is not null)
            {
                await _quotaState.RefreshNowAsync().ConfigureAwait(true);
            }
        }
        catch (Exception)
        {
            ShowUiError("refresh", "手动刷新未能完成，请稍后重试。");
        }
    }

    private async void OnStartupToggleRequested(object? sender, bool enabled)
    {
        try
        {
            await ApplySettingsAsync(_settings with { StartWithWindows = enabled })
                .ConfigureAwait(true);
        }
        catch (Exception)
        {
            _trayIcon?.SetStartupEnabled(_settings.StartWithWindows);
            _orbWindow?.SetStartupEnabled(_settings.StartWithWindows);
            ShowUiError("startup", "开机启动设置未能更新。");
        }
    }

    private void OnSettingsRequested(object? sender, EventArgs e)
    {
        try
        {
            if (_settingsWindow is not null)
            {
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(_settings)
            {
                Owner = _orbWindow
            };
            _settingsWindow.SettingsConfirmed += OnSettingsConfirmed;
            _settingsWindow.Closed += OnSettingsWindowClosed;
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }
        catch (Exception)
        {
            ShowUiError("settings", "设置窗口未能打开。");
        }
    }

    private async void OnSettingsConfirmed(object? sender, AppSettings settings)
    {
        try
        {
            await ApplySettingsAsync(settings).ConfigureAwait(true);
        }
        catch (Exception)
        {
            ShowUiError("settings", "设置未能保存。");
        }
    }

    private void OnSettingsWindowClosed(object? sender, EventArgs e)
    {
        if (_settingsWindow is null)
        {
            return;
        }

        _settingsWindow.SettingsConfirmed -= OnSettingsConfirmed;
        _settingsWindow.Closed -= OnSettingsWindowClosed;
        _settingsWindow = null;
    }

    private async Task ApplySettingsAsync(AppSettings settings)
    {
        if (_startupRegistration is not null &&
            settings.StartWithWindows != _settings.StartWithWindows)
        {
            _startupRegistration.SetEnabled(settings.StartWithWindows);
        }

        _settings = settings;
        _viewModel?.ApplySettings(settings);
        _trayIcon?.SetStartupEnabled(settings.StartWithWindows);
        _orbWindow?.SetStartupEnabled(settings.StartWithWindows);

        if (_isFullscreen)
        {
            ApplyFullscreenVisibility();
        }

        if (_settingsStore is not null)
        {
            await _settingsStore.SaveAsync(settings).ConfigureAwait(true);
        }
    }

    private void OnFullscreenChanged(object? sender, bool isFullscreen)
    {
        _isFullscreen = isFullscreen;
        ApplyFullscreenVisibility();
    }

    private void ApplyFullscreenVisibility()
    {
        if (_orbWindow is null)
        {
            return;
        }

        if (_isFullscreen && _settings.HideInFullscreen)
        {
            _detailWindow?.Hide();
            _orbWindow.Hide();
        }
        else if (!_orbWindow.IsVisible)
        {
            _orbWindow.Show();
        }
    }

    private async void OnExitRequested(object? sender, EventArgs e)
    {
        await CleanupAsync().ConfigureAwait(true);
        Shutdown(0);
    }

    private void ShowUiError(string code, string message)
    {
        var current = _quotaState?.Current;
        var state = new QuotaViewState(
            null,
            QuotaRisk.Error,
            current?.Current,
            current?.Weekly,
            DateTimeOffset.Now,
            new QuotaReadError(code, message));
        _viewModel?.Apply(state);
        _trayIcon?.SetTooltip("Codex 配额悬浮球：操作失败");
    }

    private async Task CleanupAsync()
    {
        if (Interlocked.Exchange(ref _cleanupStarted, 1) != 0)
        {
            return;
        }

        _fullscreenMonitor?.Dispose();
        if (_quotaState is not null)
        {
            _quotaState.StateChanged -= OnQuotaStateChanged;
            try
            {
                await _quotaState.DisposeAsync().ConfigureAwait(true);
            }
            catch
            {
                // Shutdown continues even when a child Codex process exits unexpectedly.
            }
        }

        _balanceHttpClient?.Dispose();
        _balanceHttpClient = null;

        _trayIcon?.Dispose();

        if (_settingsStore is not null)
        {
            try
            {
                await _settingsStore.SaveAsync(_settings).ConfigureAwait(true);
            }
            catch
            {
                // A settings write failure must not leave the process running during shutdown.
            }
        }

        _settingsWindow?.Close();
        _detailWindow?.Close();
        _orbWindow?.Close();
        _singleInstance.Dispose();
    }
}
