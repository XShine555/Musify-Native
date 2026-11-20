using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components
{
    public partial class SideBar : UserControl
    {
        NativeRoute _activePage = NativeRoute.Home;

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
                NativeRoute.Upload => NativeRoute.Music,
                NativeRoute.TrackEditor => NativeRoute.Music,
                NativeRoute.Search => NativeRoute.Explore,
                NativeRoute.PlaylistEditor => NativeRoute.Library,
                _ => page
            };

            _activePage = page;

            foreach (var button in NavigationStack.GetVisualDescendants().OfType<Button>())
            {
                var isActive = button.Tag is NativeRoute route && route == page;
                button.Classes.Set("active", isActive);

                var icon = button.GetVisualDescendants().OfType<NavigationIcon>().FirstOrDefault();
                if (icon != null)
                    icon.IsActive = isActive;
            }
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is NativeRoute destination)
            {
                PageRequested?.Invoke(destination);
            }
        }

        void OnPlaylistClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is Musify.Native.Core.ViewModels.CollectionViewModel collection)
            {
                collection.OpenCommand.Execute(null);
            }
        }
    }
}
