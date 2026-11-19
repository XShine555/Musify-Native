using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Services.Navigation;

namespace Native.Shared.Components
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

        public void SetActivePage(NativeRoute page)
        {
            _activePage = page;
            SetActive(HomeNavigation, page == NativeRoute.Home, "Home", "HomeActive");
            SetActive(ExploreNavigation, page == NativeRoute.Explore, "Explore", "ExploreActive");
            SetActive(
                LibraryNavigation,
                page == NativeRoute.Library
                    || page == NativeRoute.Albums
                    || page == NativeRoute.Favorites
                    || page == NativeRoute.Music,
                "Library",
                "LibraryActive");
            SetActive(
                ProfileNavigation,
                page == NativeRoute.Account || page == NativeRoute.UserProfile,
                "User",
                "User");
        }

        void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var button = sender as Button;
            var page = button?.Tag as NativeRoute?;
            if (button == null || page == null)
            {
                return;
            }

            PageRequested?.Invoke(page.Value);
        }

        void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
        {
            NavigationBorder.Padding = eventArgs.NewSize.Width <= 600
                ? new Avalonia.Thickness(0, 8, 0, 8)
                : new Avalonia.Thickness(0, 8, 0, 16);
        }

        static void SetActive(Button button, bool isActive, string defaultIcon, string activeIcon)
        {
            button.Classes.Set("active", isActive);

            var icon = button.GetVisualDescendants().OfType<MusifyIcon>().FirstOrDefault();
            if (icon != null)
            {
                icon.Kind = defaultIcon;
            }
        }
    }
}
