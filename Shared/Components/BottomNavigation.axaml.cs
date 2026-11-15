using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Native.Shared.Components;

public partial class BottomNavigation : UserControl
{
    private string _activePageName = "Home";
    public event Action<string>? PageRequested;

    public BottomNavigation()
    {
        InitializeComponent();
        SizeChanged += OnSizeChanged;
        Loaded += (_, _) => SetActivePage(_activePageName);
    }

    public void SetActivePage(string pageName)
    {
        _activePageName = pageName;
        SetActive(HomeNavigation, pageName == "Home", "Home", "HomeActive");
        SetActive(ExploreNavigation, pageName == "Explore", "Explore", "ExploreActive");
        SetActive(LibraryNavigation, pageName is "Library" or "Albums" or "Favorites" or "Music",
            "Library", "LibraryActive");
        SetActive(ProfileNavigation, pageName is "Account" or "UserProfile", "User", "User");
    }

    private void OnNavigationClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is not Button button || button.Tag is not string pageName)
        {
            return;
        }

        PageRequested?.Invoke(pageName);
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
