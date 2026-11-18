using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Services.Navigation;

namespace Native.Shared.Components
{
    public partial class SideBar : UserControl
    {
        private NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public SideBar()
        {
            InitializeComponent();
            Loaded += (_, _) => SetActivePage(_activePage);
        }

        public void SetActivePage(NativeRoute page)
        {
            page = page switch
            {
                NativeRoute.AlbumEditor => NativeRoute.Albums,
                NativeRoute.Upload or NativeRoute.TrackEditor => NativeRoute.Music,
                NativeRoute.Search => NativeRoute.Explore,
                NativeRoute.PlaylistEditor => NativeRoute.Library,
                _ => page
            };

            _activePage = page;

            foreach (var button in NavigationStack.GetVisualDescendants().OfType<Button>())
            {
                var isActive = button.Tag is NativeRoute destination && destination == page;
                button.Classes.Set("active", isActive);
                if (button.GetVisualDescendants().OfType<NavigationIcon>().FirstOrDefault() is { } icon)
                    icon.IsActive = isActive;
            }
        }

        private void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button { Tag: NativeRoute destination })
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
}
