using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Musify.Native.Shell
{
    public partial class MainView
    {
        const string BottomBarBrushKey = "Musify.Brush.Background.Surface";

        const string PageBrushKey = "Musify.Brush.Background.Base";

        bool ShowsBottomBar => NavigationBar.IsVisible && !_dialogs.CoversPhoneScreen;

        void OnNavigationBarPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == IsVisibleProperty)
                ApplySystemBarColor();
        }

        void ApplySystemBarColor()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (!OperatingSystem.IsAndroid()
                || topLevel == null
                || !this.TryFindResource(PageBrushKey, ActualThemeVariant, out var pageResource)
                || !this.TryFindResource(BottomBarBrushKey, ActualThemeVariant, out var barResource)
                || pageResource is not ISolidColorBrush page
                || barResource is not ISolidColorBrush bar)
                return;

            var bottomColor = ShowsBottomBar ? bar.Color : page.Color;
            topLevel.Background = CreateSystemBarBackground(page.Color, bottomColor);

            if (topLevel.InsetsManager != null)
                topLevel.InsetsManager.SystemBarColor = bottomColor;
        }

        static LinearGradientBrush CreateSystemBarBackground(Color top, Color bottom) =>
            new LinearGradientBrush()
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(top, 0),
                    new GradientStop(top, 0.5),
                    new GradientStop(bottom, 0.5),
                    new GradientStop(bottom, 1),
                },
            };
    }
}
