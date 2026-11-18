using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Services.Navigation;

namespace Native.Shared.Components
{
    public partial class BottomNavigation : UserControl
    {
        private NativeRoute _activePage = NativeRoute.Home;

        public event Action<NativeRoute>? PageRequested;

        public BottomNavigation()
        {
            InitializeComponent();
            SizeChanged += OnSizeChanged;
            Loaded += (_, _) => SetActivePage(_activePage);
        }

        public void SetActivePage(NativeRoute page)
        {
            _activePage = page;
            SetActive(HomeNavigation, page == NativeRoute.Home, "Home", "HomeActive");
            SetActive(ExploreNavigation, page == NativeRoute.Explore, "Explore", "ExploreActive");
            SetActive(
                LibraryNavigation,
                page is NativeRoute.Library or NativeRoute.Albums or NativeRoute.Favorites or NativeRoute.Music,
                "Library",
                "LibraryActive");
            SetActive(ProfileNavigation, page is NativeRoute.Account or NativeRoute.UserProfile, "User", "User");
        }

        private void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button button || button.Tag is not NativeRoute page)
            {
                return;
            }

            PageRequested?.Invoke(page);
        }

        private void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
        {
            NavigationBorder.Padding = eventArgs.NewSize.Width <= 600
                ? new Avalonia.Thickness(0, 8, 0, 8)
                : new Avalonia.Thickness(0, 8, 0, 16);
        }

        private static void SetActive(Button button, bool isActive, string defaultIcon, string activeIcon)
        {
            button.Classes.Set("active", isActive);
            if (button.GetVisualDescendants().OfType<MusifyIcon>().FirstOrDefault() is { } icon)
            {
                icon.Kind = defaultIcon;
            }
        }
    }
}
