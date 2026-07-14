using QuotaOrb.Core.Domain;
using QuotaOrb.Windows.ViewModels;

namespace QuotaOrb.Windows.Tests.ViewModels;

public sealed class OrbViewModelTests
{
    private static readonly DateTimeOffset Now =
        DateTimeOffset.Parse("2026-07-13T12:00:00+08:00");

    [Fact]
    public void Apply_WithSafeState_MapsTextLiquidAndPalette()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var state = new QuotaViewState(
            62,
            QuotaRisk.Safe,
            new QuotaWindow(14, TimeSpan.FromHours(5), Now.AddHours(4)),
            new QuotaWindow(38, TimeSpan.FromDays(7), Now.AddDays(2)),
            Now,
            null);

        viewModel.Apply(state);

        Assert.Equal("62", viewModel.DisplayText);
        Assert.Equal(42.16, viewModel.LiquidHeight, precision: 2);
        Assert.Equal("Safe", viewModel.PaletteKey);
        Assert.Equal("4小时后", viewModel.ResetValue);
    }

    [Fact]
    public void Apply_WithSevenDaySafeState_MapsRichMetadata()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var state = new QuotaViewState(
            81,
            QuotaRisk.Safe,
            new QuotaWindow(19, TimeSpan.FromDays(7), Now.AddDays(6).AddHours(18)),
            null,
            Now,
            null);

        viewModel.Apply(state);

        Assert.Equal(81d, viewModel.RemainingPercent);
        Assert.Equal(0.81d, viewModel.RemainingRatio, precision: 2);
        Assert.Equal("状态良好", viewModel.StatusText);
        Assert.Equal("7D", viewModel.WindowBadgeText);
        Assert.Equal("6D", viewModel.ResetBadgeText);
        Assert.True(viewModel.IsDataAvailable);
    }

    [Fact]
    public void Apply_WithError_ClearsRichMetadataInsteadOfLeakingOldQuota()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        viewModel.Apply(new QuotaViewState(
            81,
            QuotaRisk.Safe,
            new QuotaWindow(19, TimeSpan.FromDays(7), Now.AddDays(6)),
            null,
            Now,
            null));

        viewModel.Apply(new QuotaViewState(
            null,
            QuotaRisk.Error,
            null,
            null,
            Now.AddMinutes(1),
            new QuotaReadError("timeout", "Codex request timed out.")));

        Assert.Equal(0d, viewModel.RemainingPercent);
        Assert.Equal(0d, viewModel.RemainingRatio);
        Assert.Equal("读取失败", viewModel.StatusText);
        Assert.Equal("--", viewModel.WindowBadgeText);
        Assert.Equal("--", viewModel.ResetBadgeText);
        Assert.False(viewModel.IsDataAvailable);
    }

    [Fact]
    public void Apply_WithError_ShowsErrorMarkerAndSafeMessage()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var error = new QuotaReadError("timeout", "Codex request timed out.");
        var state = new QuotaViewState(
            null,
            QuotaRisk.Error,
            null,
            null,
            Now,
            error);

        viewModel.Apply(state);

        Assert.Equal("!", viewModel.DisplayText);
        Assert.Equal("Error", viewModel.PaletteKey);
        Assert.Equal(error.Message, viewModel.ErrorMessage);
    }

    [Fact]
    public void Apply_WithMissingWeeklyWindow_ShowsUnavailable()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var state = new QuotaViewState(
            73,
            QuotaRisk.Safe,
            new QuotaWindow(27, TimeSpan.FromHours(5), Now.AddHours(4)),
            null,
            Now,
            null);

        viewModel.Apply(state);

        Assert.Equal("暂不可用", viewModel.WeeklyValue);
    }

    [Fact]
    public void Apply_RaisesOneBatchedPropertyChange()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var changes = new List<string?>();
        viewModel.PropertyChanged += (_, eventArgs) => changes.Add(eventArgs.PropertyName);
        var state = new QuotaViewState(
            40,
            QuotaRisk.Warning,
            new QuotaWindow(60, TimeSpan.FromHours(5), Now.AddHours(4)),
            null,
            Now,
            null);

        viewModel.Apply(state);

        Assert.Equal(new string?[] { null }, changes);
    }

    [Fact]
    public void Apply_UsesReturnedDurationsForDetailLabels()
    {
        var viewModel = new OrbViewModel(new FixedTimeProvider(Now));
        var state = new QuotaViewState(
            82,
            QuotaRisk.Safe,
            new QuotaWindow(18, TimeSpan.FromDays(7), Now.AddDays(7)),
            null,
            Now,
            null);

        viewModel.Apply(state);

        Assert.Equal("每周", viewModel.CurrentLabel);
        Assert.Equal("次级窗口", viewModel.WeeklyLabel);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
