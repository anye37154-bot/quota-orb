using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using QuotaOrb.Windows.ViewModels;
using QuotaOrb.Windows.Windows;

namespace QuotaOrb.Windows.Tests.Windows;

public sealed class FloatingOrbWindowTests
{
    [Fact]
    public void Constructor_DoesNotRenderCompactWindowBadges()
    {
        RunInSta(() =>
        {
            var window = new FloatingOrbWindow(new OrbViewModel());
            var content = Assert.IsAssignableFrom<DependencyObject>(window.Content);
            var textBindings = EnumerateVisualDescendants<TextBlock>(content)
                .Select(text => BindingOperations.GetBinding(text, TextBlock.TextProperty)?.Path.Path)
                .Where(path => path is not null)
                .ToArray();

            Assert.DoesNotContain("WindowBadgeText", textBindings);
            Assert.DoesNotContain("ResetBadgeText", textBindings);
        });
    }

    [Fact]
    public void Constructor_BuildsApprovedGlassLayersAndMotion()
    {
        RunInSta(() =>
        {
            var window = new FloatingOrbWindow(new OrbViewModel());
            var expectedNames = new[]
            {
                "GroundShadow", "AuraRing", "OuterGlassRim", "InnerGlassRim",
                "BackLiquid", "FrontLiquid", "TickRing", "Bubble1", "Bubble2",
                "Bubble3", "SweepHighlight"
            };

            foreach (var name in expectedNames)
            {
                Assert.NotNull(window.FindName(name));
            }

            var storyboard = Assert.IsType<System.Windows.Media.Animation.Storyboard>(
                window.FindResource("AmbientMotionStoryboard"));
            var floatAnimation = Assert.Single(
                storyboard.Children
                    .OfType<System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames>()
                    .Where(animation =>
                        System.Windows.Media.Animation.Storyboard.GetTargetName(animation) ==
                        "OrbTranslateY"));
            Assert.Equal(
                TimeSpan.FromSeconds(2.8),
                floatAnimation.KeyFrames[^1].KeyTime.TimeSpan);
        });
    }

    [Fact]
    public void Constructor_UsesExpandedHostAndOrbOnlyHitTarget()
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new FloatingOrbWindow(new OrbViewModel());
                var hitTarget = Assert.IsAssignableFrom<System.Windows.FrameworkElement>(
                    window.FindName("OrbHitTarget"));
                var shadowLayer = Assert.IsAssignableFrom<System.Windows.FrameworkElement>(
                    window.FindName("ShadowLayer"));

                Assert.Equal(112d, window.Width);
                Assert.Equal(112d, window.Height);
                Assert.Equal(84d, hitTarget.Width);
                Assert.Equal(84d, hitTarget.Height);
                Assert.False(shadowLayer.IsHitTestVisible);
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

    [Fact]
    public void AttachDetailWindow_BeforeOwnerIsShown_DoesNotThrow()
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                var viewModel = new OrbViewModel();
                var orb = new FloatingOrbWindow(viewModel);
                var detail = new DetailFlyoutWindow(viewModel);

                orb.AttachDetailWindow(detail);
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

    private static IEnumerable<T> EnumerateVisualDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in EnumerateVisualDescendants<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
