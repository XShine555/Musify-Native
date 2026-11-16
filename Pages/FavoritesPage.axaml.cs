using Avalonia.Controls;
using Avalonia.VisualTree;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class FavoritesPage : UserControl
{
    public FavoritesPage()
    {
        InitializeComponent();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
        AttachedToVisualTree += (_, _) => UpdateResponsiveLayout(Bounds.Width);
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        DesktopFavorites.IsVisible = !isCompact;
        MobileFavorites.IsVisible = isCompact;
    }
}
