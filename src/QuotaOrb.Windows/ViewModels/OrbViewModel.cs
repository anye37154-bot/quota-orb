using System.ComponentModel;
using System.Windows.Threading;
using QuotaOrb.Core.Domain;
using QuotaOrb.Core.Settings;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;
using WpfSolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace QuotaOrb.Windows.ViewModels;

public sealed class OrbViewModel : INotifyPropertyChanged
{
    private const double ChamberDiameter = 68d;
    private static readonly WpfBrush SafeBrush = CreateBrush(0x9F, 0xCA, 0xF3);
    private static readonly WpfBrush WarningBrush = CreateBrush(0xF5, 0xD4, 0x9E);
    private static readonly WpfBrush CriticalBrush = CreateBrush(0xF4, 0xAD, 0x9F);
    private static readonly WpfBrush ErrorBrush = CreateBrush(0xF2, 0xA0, 0xA6);
    private readonly Dispatcher _dispatcher;
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset? _lastSuccessfulAt;

    public OrbViewModel(
        TimeProvider? timeProvider = null,
        Dispatcher? dispatcher = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _dispatcher = dispatcher ?? Dispatcher.CurrentDispatcher;
        DisplayText = "…";
        CaptionText = "加载中";
        PaletteKey = "Safe";
        LiquidBrush = SafeBrush;
        CurrentValue = "暂不可用";
        WeeklyValue = "暂不可用";
        CurrentLabel = "当前窗口";
        WeeklyLabel = "次级窗口";
        ResetValue = "暂不可用";
        LastRefreshValue = "暂无成功记录";
        ErrorMessage = string.Empty;
        LiquidHeight = ChamberDiameter * 0.36;
        AnimationsEnabled = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DisplayText { get; private set; }

    public string CaptionText { get; private set; }

    public double LiquidHeight { get; private set; }

    public string PaletteKey { get; private set; }

    public WpfBrush LiquidBrush { get; private set; }

    public string CurrentValue { get; private set; }

    public string WeeklyValue { get; private set; }

    public string CurrentLabel { get; private set; }

    public string WeeklyLabel { get; private set; }

    public string ResetValue { get; private set; }

    public string LastRefreshValue { get; private set; }

    public string ErrorMessage { get; private set; }

    public bool HasError { get; private set; }

    public bool AnimationsEnabled { get; private set; }

    public double RemainingPercent { get; private set; }

    public double RemainingRatio { get; private set; }

    public string StatusText { get; private set; } = "加载中";

    public string WindowBadgeText { get; private set; } = "--";

    public string ResetBadgeText { get; private set; } = "--";

    public bool IsDataAvailable { get; private set; }

    public bool CanAnimate =>
        AnimationsEnabled && System.Windows.SystemParameters.ClientAreaAnimation;

    public void Apply(QuotaViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(() => Apply(state));
            return;
        }

        HasError = state.Risk == QuotaRisk.Error;
        PaletteKey = GetPaletteKey(state.Risk);
        LiquidBrush = GetBrush(state.Risk);
        DisplayText = state.Risk switch
        {
            QuotaRisk.Error => "!",
            QuotaRisk.Loading => "…",
            _ => state.DisplayPercent?.ToString() ?? "—"
        };
        CaptionText = state.Risk switch
        {
            QuotaRisk.Error => "读取失败",
            QuotaRisk.Loading => "加载中",
            _ => "% 剩余"
        };
        IsDataAvailable = state.Risk is not QuotaRisk.Error and not QuotaRisk.Loading
            && state.DisplayPercent is not null;
        RemainingPercent = IsDataAvailable
            ? Math.Clamp(state.DisplayPercent!.Value, 0d, 100d)
            : 0d;
        RemainingRatio = RemainingPercent / 100d;
        StatusText = state.Risk switch
        {
            QuotaRisk.Safe => "状态良好",
            QuotaRisk.Warning => "需要留意",
            QuotaRisk.Critical => "即将耗尽",
            QuotaRisk.Error => "读取失败",
            _ => "加载中"
        };
        var activeWindow = FindActiveWindow(state);
        WindowBadgeText = IsDataAvailable ? FormatWindowBadge(activeWindow) : "--";
        ResetBadgeText = IsDataAvailable ? FormatResetBadge(activeWindow) : "--";
        LiquidHeight = state.Risk switch
        {
            QuotaRisk.Error => ChamberDiameter,
            QuotaRisk.Loading => ChamberDiameter * 0.36,
            _ => ChamberDiameter * RemainingRatio
        };
        CurrentValue = FormatWindow(state.Current);
        WeeklyValue = FormatWindow(state.Weekly);
        CurrentLabel = FormatWindowLabel(state.Current, "当前窗口");
        WeeklyLabel = FormatWindowLabel(state.Weekly, "次级窗口");
        ResetValue = FormatReset(FindNextResetWindow(state));
        ErrorMessage = state.Error?.Message ?? string.Empty;

        if (!HasError && state.Risk != QuotaRisk.Loading)
        {
            _lastSuccessfulAt = state.UpdatedAt;
        }

        LastRefreshValue = _lastSuccessfulAt is null
            ? "暂无成功记录"
            : _lastSuccessfulAt.Value.ToLocalTime().ToString("HH:mm");

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    public void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.Invoke(() => ApplySettings(settings));
            return;
        }

        AnimationsEnabled = settings.AnimationsEnabled;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private string FormatReset(QuotaWindow? window)
    {
        if (window?.ResetsAt is null)
        {
            return "暂不可用";
        }

        var remaining = window.ResetsAt.Value - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.FromMinutes(1))
        {
            return "刚刚";
        }

        if (remaining >= TimeSpan.FromHours(36))
        {
            var days = Math.Max(1, (int)Math.Round(
                remaining.TotalDays,
                MidpointRounding.AwayFromZero));
            return $"{days}天后";
        }

        if (remaining >= TimeSpan.FromHours(1))
        {
            var hours = Math.Max(1, (int)Math.Round(
                remaining.TotalHours,
                MidpointRounding.AwayFromZero));
            return $"{hours}小时后";
        }

        var minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
        return $"{minutes}分钟后";
    }

    private static string FormatWindow(QuotaWindow? window) =>
        window is null
            ? "暂不可用"
            : $"{Math.Round(window.RemainingPercent, MidpointRounding.AwayFromZero):0}% 剩余";

    private static string FormatWindowLabel(QuotaWindow? window, string fallback)
    {
        if (window?.Duration is null)
        {
            return fallback;
        }

        var duration = window.Duration.Value;
        if (Math.Abs(duration.TotalDays - 7d) < 0.01d)
        {
            return "每周";
        }

        if (duration.TotalHours >= 24d)
        {
            return $"{Math.Round(duration.TotalDays, MidpointRounding.AwayFromZero):0} 天";
        }

        if (duration.TotalMinutes >= 60d)
        {
            return $"{Math.Round(duration.TotalHours, MidpointRounding.AwayFromZero):0} 小时";
        }

        return $"{Math.Max(1, Math.Round(duration.TotalMinutes, MidpointRounding.AwayFromZero)):0} 分钟";
    }

    private static QuotaWindow? FindNextResetWindow(QuotaViewState state) =>
        new[] { state.Current, state.Weekly }
            .Where(window => window is not null)
            .Cast<QuotaWindow>()
            .Where(window => window.ResetsAt is not null)
            .OrderBy(window => window.ResetsAt)
            .FirstOrDefault();

    private static QuotaWindow? FindActiveWindow(QuotaViewState state) =>
        new[] { state.Current, state.Weekly }
            .Where(window => window is not null)
            .Cast<QuotaWindow>()
            .OrderBy(window => window.RemainingPercent)
            .FirstOrDefault();

    private static string FormatWindowBadge(QuotaWindow? window)
    {
        if (window?.Duration is null)
        {
            return "--";
        }

        var duration = window.Duration.Value;
        if (Math.Abs(duration.TotalDays - 7d) < 0.01d)
        {
            return "7D";
        }

        if (duration.TotalDays >= 1d)
        {
            return $"{Math.Max(1, (int)Math.Round(duration.TotalDays))}D";
        }

        if (duration.TotalHours >= 1d)
        {
            return $"{Math.Max(1, (int)Math.Round(duration.TotalHours))}H";
        }

        return "<1H";
    }

    private string FormatResetBadge(QuotaWindow? window)
    {
        if (window?.ResetsAt is null)
        {
            return "--";
        }

        var remaining = window.ResetsAt.Value - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero || remaining < TimeSpan.FromHours(1))
        {
            return "<1H";
        }

        return remaining >= TimeSpan.FromDays(1)
            ? $"{Math.Max(1, (int)Math.Floor(remaining.TotalDays))}D"
            : $"{Math.Max(1, (int)Math.Floor(remaining.TotalHours))}H";
    }

    private static string GetPaletteKey(QuotaRisk risk) => risk switch
    {
        QuotaRisk.Warning => "Warning",
        QuotaRisk.Critical => "Critical",
        QuotaRisk.Error => "Error",
        _ => "Safe"
    };

    private static WpfBrush GetBrush(QuotaRisk risk) => risk switch
    {
        QuotaRisk.Warning => WarningBrush,
        QuotaRisk.Critical => CriticalBrush,
        QuotaRisk.Error => ErrorBrush,
        _ => SafeBrush
    };

    private static WpfBrush CreateBrush(byte red, byte green, byte blue)
    {
        var brush = new WpfSolidColorBrush(WpfColor.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
