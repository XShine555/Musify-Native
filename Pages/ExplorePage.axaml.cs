using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Native.Pages;

public partial class ExplorePage : UserControl
{
    public event Action<string>? GenreSelected;

    public ExplorePage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        GenreList.LayoutUpdated += (_, _) => UpdateResponsiveLayout();
    }

    private void UpdateResponsiveLayout()
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width;
        var compact = applicationWidth <= 1024;
        PageContent.Margin = compact ? new Avalonia.Thickness(24, 16, 24, 24) : new Avalonia.Thickness(24);
        foreach (var button in GenreList.GetVisualDescendants().OfType<Button>()) button.MinWidth = compact ? 48 : 0;
    }

    private void OnGenreClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: string genre } && !string.IsNullOrWhiteSpace(genre))
            GenreSelected?.Invoke(genre);
    }
}
