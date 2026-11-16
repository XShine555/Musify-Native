using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Native.Shared.Components;

public partial class SideBar : UserControl
{
    private string _activePageName = "Home";
    public event Action<string>? PageRequested;

    public SideBar()
    {
        InitializeComponent();
        Loaded += (_, _) => SetActivePage(_activePageName);
    }

    public void SetActivePage(string pageName)
    {
        pageName = pageName switch { "AlbumEditor" => "Albums", "Upload" or "TrackEditor" => "Music", "Search" => "Explore", "PlaylistEditor" => "Library", _ => pageName };
        _activePageName = pageName;
        foreach (var button in NavigationStack.GetVisualDescendants().OfType<Button>())
        {
            var isActive = button.Tag is string destination && destination == pageName;
            button.Classes.Set("active", isActive);
            if (button.GetVisualDescendants().OfType<NavigationIcon>().FirstOrDefault() is { } icon) icon.IsActive = isActive;
        }
    }

    private void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: string destination })
        {
            PageRequested?.Invoke(destination);
        }
    }

    private void OnPlaylistClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: Native.Core.ViewModels.CollectionViewModel collection })
        {
            collection.OpenCommand.Execute(null);
        }
    }

}
