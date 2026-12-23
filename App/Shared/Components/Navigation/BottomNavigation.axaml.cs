using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components.Navigation
{
    public partial class BottomNavigation : UserControl
    {
        NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public BottomNavigation()
        {
            InitializeComponent();
            Loaded += (_, _) => SetActivePage(_activePage);
        }

        public void SetAccount(bool isSignedIn, bool isAdministrator)
        {
            LibraryNavigation.IsVisible = isSignedIn;
            AdminNavigation.IsVisible = isSignedIn && isAdministrator;
        }

        public void SetActivePage(NativeRoute page)
        {
            _activePage = page;
            MainItems.IsVisible = !page.IsAdministration();
            AdminItems.IsVisible = page.IsAdministration();
            AdminOverviewNavigation.Classes.Set("active", page == NativeRoute.AdminOverview);
            AdminSongsNavigation.Classes.Set("active", page == NativeRoute.AdminSongs);
            AdminPlaylistsNavigation.Classes.Set("active", page == NativeRoute.AdminPlaylists);
            AdminAlbumsNavigation.Classes.Set("active", page == NativeRoute.AdminAlbums);
            HomeNavigation.Classes.Set("active", page == NativeRoute.Home);
            LibraryNavigation.Classes.Set(
                "active",
                page == NativeRoute.Library
                    || page == NativeRoute.Favorites
                    || page == NativeRoute.Music
                    || page == NativeRoute.Collection
                    || page == NativeRoute.PlaylistEditor);
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button button || button.Tag is not NativeRoute page)
            {
                return;
            }

            PageRequested?.Invoke(page);
        }
    }
}
