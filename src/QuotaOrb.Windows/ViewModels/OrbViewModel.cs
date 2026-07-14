using System.ComponentModel;
using System.Globalization;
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
        NoticeMessage = string.Empty;
        SourceName = "Codex 官方";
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

    public string NoticeMessage { get; private set; }

    public string SourceName { get; private set; }

    public bool HasError { get; private set; }

    public bool IsStale { get; private set; }

    public bool HasNotice { get; private set; }

    public bool ShowsPercent { get; private set; }

    public bool AnimationsEnabled { get; private set; }

    public double RemainingPercent { get; private set; }

    public double RemainingRatio { get; private set; }

    public string StatusText { get; private set; } = "加载中";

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

        IsStale = state.IsStale;
        HasNotice = !string.IsNullOrWhiteSpace(state.UnsupportedReason);
        HasError = state.Risk == QuotaRisk.Error && !IsStale && !HasNotice;
        SourceName = !string.IsNullOrWhiteSpace(state.SourceName)
            ? state.SourceName
            : state.Balance?.DisplayName ?? "Codex 官方";
        NoticeMessage = state.UnsupportedReason ?? string.Empty;
        ErrorMessage = state.Error?.Message ?? string.Empty;

        if (HasNotice)
        {
            ApplyUnsupported();
        }
        else if (state.Balance is not null && !HasError)
        {
            ApplyBalance(state.Balance);
        }
        else
        {
            ApplyQuota(state);
        }

        if (IsStale)
        {
            PaletteKey = "Warning";
            LiquidBrush = WarningBrush;
            StatusText = "数据已过期";
        }

        if (!HasError && !HasNotice && !IsStale && state.Risk != QuotaRisk.Loading)
        {
            _lastSuccessfulAt = state.Balance?.FetchedAt ?? state.UpdatedAt;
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

    private void ApplyQuota(QuotaViewState state)
    {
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
        ShowsPercent = state.Risk is not QuotaRisk.Error and not QuotaRisk.Loading
            && state.DisplayPercent is not null;
        IsDataAvailable = ShowsPercent;
        RemainingPercent = IsDataAvailable
            ? Math.Clamp(state.DisplayPercent!.Value, 0d, 100d)
            : 0d;
        RemainingRatio = RemainingPercent / 100d;
        StatusText = IsStale ? "数据已过期" : state.Risk switch
        {
            QuotaRisk.Safe => "状态良好",
            QuotaRisk.Warning => "需要留意",
            QuotaRisk.Critical => "即将耗尽",
            QuotaRisk.Error => "读取失败",
            _ => "加载中"
        };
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
    }

    private void ApplyBalance(BalanceSnapshot balance)
    {
        var isKeyLimit = balance.Kind == BalanceKind.ApiKeyLimitRemaining;
        var semantic = isKeyLimit ? "密钥剩余额度" : "账户余额";
        var hasAmount = balance.Amounts.Count > 0;

        DisplayText = hasAmount ? FormatAmount(balance.Amounts[0]) : "—";
        CaptionText = hasAmount
            ? semantic
            : isKeyLimit && !string.IsNullOrWhiteSpace(balance.Note)
                ? "未设置上限"
                : "余额暂不可用";
        StatusText = hasAmount
            ? isKeyLimit ? "额度可用" : "余额可用"
            : CaptionText;
        PaletteKey = "Safe";
        LiquidBrush = SafeBrush;
        ShowsPercent = false;
        IsDataAvailable = true;
        RemainingPercent = 0d;
        RemainingRatio = 0d;
        LiquidHeight = ChamberDiameter * 0.5;
        CurrentLabel = semantic;
        CurrentValue = hasAmount
            ? string.Join(" · ", balance.Amounts.Select(FormatAmount))
            : CaptionText;
        WeeklyLabel = "来源";
        WeeklyValue = SourceName;
        ResetValue = "无重置时间";
    }

    private void ApplyUnsupported()
    {
        DisplayText = "—";
        CaptionText = "暂不支持";
        StatusText = "暂不支持";
        PaletteKey = "Safe";
        LiquidBrush = SafeBrush;
        ShowsPercent = false;
        IsDataAvailable = false;
        RemainingPercent = 0d;
        RemainingRatio = 0d;
        LiquidHeight = ChamberDiameter * 0.5;
        CurrentLabel = "说明";
        CurrentValue = NoticeMessage;
        WeeklyLabel = "来源";
        WeeklyValue = SourceName;
        ResetValue = "暂不可用";
    }

    private static string FormatAmount(BalanceAmount amount)
    {
        var value = amount.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        return amount.Currency.Trim().ToUpperInvariant() switch
        {
            "USD" => $"${value}",
            "CNY" or "RMB" => $"¥{value}",
            var currency => $"{value} {currency}"
        };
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
