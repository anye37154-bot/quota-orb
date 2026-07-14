using QuotaOrb.Core.Settings;
using QuotaOrb.Core.Domain;
using QuotaOrb.Windows.ViewModels;
using QuotaOrb.Windows.Windows;

namespace QuotaOrb.Windows.Tests.Windows;

public sealed class DetailFlyoutWindowTests
{
    [Fact]
    public void Constructor_WithErrorState_UsesRoseStatusBadge()
    {
        RunInSta(() =>
        {
            var viewModel = new OrbViewModel();
            viewModel.Apply(new QuotaViewState(
                null,
                QuotaRisk.Error,
                null,
                null,
                DateTimeOffset.Parse("2026-07-13T14:00:00+08:00"),
                new QuotaReadError("timeout", "Codex request timed out.")));
            var window = new DetailFlyoutWindow(viewModel);
            var root = Assert.IsAssignableFrom<System.Windows.FrameworkElement>(window.Content);
            root.Measure(new System.Windows.Size(292, 276));
            root.Arrange(new System.Windows.Rect(0, 0, 292, 276));
            root.UpdateLayout();

            var badge = Assert.IsType<System.Windows.Controls.Border>(
                window.FindName("StatusBadge"));
            var badgeText = Assert.IsType<System.Windows.Controls.TextBlock>(
                window.FindName("StatusBadgeText"));

            Assert.Equal(
                System.Windows.Media.Color.FromRgb(0xFF, 0xE8, 0xEA),
                Assert.IsType<System.Windows.Media.SolidColorBrush>(badge.Background).Color);
            Assert.Equal(
                System.Windows.Media.Color.FromRgb(0xA1, 0x4D, 0x58),
                Assert.IsType<System.Windows.Media.SolidColorBrush>(badgeText.Foreground).Color);
        });
    }

    [Fact]
    public void Constructor_BuildsGlassConsoleAtApprovedSize()
    {
        RunInSta(() =>
        {
            var viewModel = new OrbViewModel();
            var window = new DetailFlyoutWindow(viewModel);

            Assert.Equal(292d, window.Width);
            Assert.Equal(276d, window.Height);
            Assert.NotNull(window.FindName("GlassConsoleBorder"));
            Assert.NotNull(window.FindName("PrimaryProgress"));
            Assert.NotNull(window.FindName("CurrentMetricTile"));
            Assert.NotNull(window.FindName("WeeklyMetricTile"));
        });
    }

    [Fact]
    public void Constructor_WithOpenRouterBalance_BindsSourceAndKeyLimitSemantics()
    {
        RunInSta(() =>
        {
            var now = DateTimeOffset.Parse("2026-07-14T12:00:00+08:00");
            var viewModel = new OrbViewModel();
            viewModel.Apply(new QuotaViewState(
                null,
                QuotaRisk.Safe,
                null,
                null,
                now,
                null)
            {
                Balance = new BalanceSnapshot(
                    "openrouter",
                    "OpenRouter",
                    BalanceKind.ApiKeyLimitRemaining,
                    new[] { new BalanceAmount(12.34m, "USD") },
                    now),
                SourceName = "CC Switch · OpenRouter"
            });
            var window = new DetailFlyoutWindow(viewModel);
            var root = Assert.IsAssignableFrom<System.Windows.FrameworkElement>(window.Content);
            root.Measure(new System.Windows.Size(292, 276));
            root.Arrange(new System.Windows.Rect(0, 0, 292, 276));
            root.UpdateLayout();
            var source = Assert.IsType<System.Windows.Controls.TextBlock>(
                window.FindName("SourceNameText"));
            var caption = Assert.IsType<System.Windows.Controls.TextBlock>(
                window.FindName("PrimaryCaption"));
            var progress = Assert.IsType<System.Windows.Controls.ProgressBar>(
                window.FindName("PrimaryProgress"));

            Assert.Equal("CC Switch · OpenRouter", source.Text);
            Assert.Equal("密钥剩余额度", caption.Text);
            Assert.Equal(System.Windows.Visibility.Collapsed, progress.Visibility);
        });
    }

    [Fact]
    public void ShowAndHideAnimated_WithAnimationsDisabled_DoesNotThrow()
    {
        RunInSta(() =>
        {
            var viewModel = new OrbViewModel();
            viewModel.ApplySettings(new AppSettings { AnimationsEnabled = false });
            var window = new DetailFlyoutWindow(viewModel);

            window.ShowAnimated();
            Assert.True(window.IsVisible);
            window.HideAnimated();
            Assert.False(window.IsVisible);
            window.Close();
        });
    }

    private static void RunInSta(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                captured = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(captured);
    }
}
