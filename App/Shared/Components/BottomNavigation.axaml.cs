using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Shared.Components
{
    public partial class BottomNavigation : UserControl
    {
        NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public BottomNavigation()
        {
            InitializeComponent();
            SizeChanged += OnSizeChanged;
            Loaded += (_, _) => SetActivePage(_activePage);
        }

        // An administrator's "More" opens the administration overview, as in the web.
        public void SetAdministrator(bool isAdministrator) =>
            ProfileNavigation.Tag = isAdministrator ? NativeRoute.AdminOverview : NativeRoute.Account;

        public void SetActivePage(NativeRoute page)
        {
            _activePage = page;
            MainItems.IsVisible = !page.IsAdministration();
            AdminItems.IsVisible = page.IsAdministration();
            AdminOverviewNavigation.Classes.Set("active", page == NativeRoute.AdminOverview);
            AdminSongsNavigation.Classes.Set("active", page == NativeRoute.AdminSongs);
            AdminPlaylistsNavigation.Classes.Set("active", page == NativeRoute.AdminPlaylists);
            HomeNavigation.Classes.Set("active", page == NativeRoute.Home);
            ExploreNavigation.Classes.Set("active", page == NativeRoute.Explore || page == NativeRoute.Search);
            LibraryNavigation.Classes.Set(
                "active",
                page == NativeRoute.Library
                    || page == NativeRoute.Favorites
                    || page == NativeRoute.Music
                    || page == NativeRoute.Collection);
            ProfileNavigation.Classes.Set("active", page == NativeRoute.Account || page == NativeRoute.UserProfile);
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button button || button.Tag is not NativeRoute page)
            {
                return;
            }

            PageRequested?.Invoke(page);
        }

        void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
        {
            NavigationBorder.Padding = eventArgs.NewSize.Width <= 600
                ? new Avalonia.Thickness(0, 12, 0, 12)
                : new Avalonia.Thickness(0, 12, 0, 16);
        }
    }
}
