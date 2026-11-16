using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Native.Shared.Components;

public partial class QueuePanel : UserControl
{
    private bool _isMobileLayout;
    public event Action? CloseRequested;

    public QueuePanel()
    {
        InitializeComponent();
        SizeChanged += OnSizeChanged;
    }

    public void SetResponsiveMode(bool isMobile)
    {
        _isMobileLayout = isMobile;
        ApplyResponsiveLayout();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();

    private void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
    {
        ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        var isMobile = _isMobileLayout;
        QueueSurface.Classes.Set("mobile", isMobile);
        QueueSurface.Padding = isMobile ? new Avalonia.Thickness(24) : new Avalonia.Thickness(16);
        DesktopHeader.IsVisible = !isMobile;
        DesktopCurrentTrack.IsVisible = !isMobile && ((DataContext as Native.Core.ViewModels.MusifyViewModel)?.Player.HasCurrentTrack ?? false);
        QueueDivider.IsVisible = !isMobile;
        MobileHeader.IsVisible = isMobile;
        MobileNowPlayingLabel.IsVisible = isMobile;
        MobileCurrentTrack.IsVisible = isMobile && ((DataContext as Native.Core.ViewModels.MusifyViewModel)?.Player.HasCurrentTrack ?? false);
        UpNextText.Text = isMobile ? "Up next" : "UP NEXT";
        UpNextText.Classes.Set("mobile", isMobile);
        UpNextHeader.Margin = isMobile ? new Avalonia.Thickness(0, 24, 0, 8) : new Avalonia.Thickness(0, 0, 0, 12);
    }
}
