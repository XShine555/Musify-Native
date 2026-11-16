using Avalonia;
using Native.Core.Features.Player;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using System.ComponentModel;
using Native.Core.ViewModels;

namespace Native.Shared.Components;

public partial class PlayerBar : UserControl
{
    private double _applicationWidth;
    private MusifyViewModel? _viewModel;
    public event Action? QueueRequested;
    public event Action? NowPlayingRequested;

    public PlayerBar()
    {
        InitializeComponent();
        SizeChanged += OnSizeChanged;
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += (_, _) => ObserveViewModel();
        DetachedFromVisualTree += (_, _) => StopObserving();
        ProgressSlider.AttachPointerInput(() => (DataContext as MusifyViewModel)?.Player.SeekCommand.Execute(null));
        VolumeSlider.AttachPointerInput(null);
        ProgressSlider.KeyUp += (_, _) => (DataContext as MusifyViewModel)?.Player.SeekCommand.Execute(null);
    }

    public void SetApplicationWidth(double width)
    {
        _applicationWidth = width;
        ApplyResponsiveLayout();
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
    {
        if (_applicationWidth <= 0)
        {
            _applicationWidth = eventArgs.NewSize.Width;
        }
        ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        var isCompact = _applicationWidth <= 600;
        var isTablet = _applicationWidth <= 1024;
        ProgressPanel.IsVisible = !isCompact;
        DevicePanel.IsVisible = !isCompact;
        DevicePanel.MinWidth = isTablet ? 160 : 200;
        VolumeSlider.MinWidth = isTablet ? 40 : 80;
        ShuffleButton.IsVisible = !isCompact;
        RepeatButton.IsVisible = !isCompact;
        PreviousButton.Width = PreviousButton.Height = isCompact ? 48 : 20;
        NextButton.Width = NextButton.Height = isCompact ? 48 : 20;
        ShuffleButton.Width = RepeatButton.Width = 20;
        PlayButton.Width = PlayButton.Height = isCompact ? 48 : 40;
        LikeButton.Width = LikeButton.Height = isCompact ? 48 : 24;
        PlayButton.Padding = new Thickness(0);
        PlaybackPanel.MinWidth = isCompact ? 0 : 216;
        PlaybackPanel.RowDefinitions[0].Height = new GridLength(isCompact ? 48 : 40);
        PlaybackPanel.RowDefinitions[1].Height = new GridLength(isCompact ? 0 : 14);
        PlaybackPanel.RowSpacing = isCompact ? 0 : 8;
        PlaybackPanel.Margin = isCompact ? new Thickness(8, 0, 0, 0) : new Thickness(0);
        PlaybackButtons.Margin = isCompact ? new Thickness(0) : new Thickness(-4, 0, 0, 0);
        CurrentCover.Width = CurrentCover.Height = isCompact ? 48 : 56;
        CurrentDetails.MinWidth = isCompact ? 0 : 98;
        CurrentTrackPanel.HorizontalAlignment = isCompact ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Left;
        CurrentTrackPanel.ColumnSpacing = isCompact ? 8 : 12;
        CurrentTrackPanel.ColumnDefinitions[1].Width = isCompact ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        PlaybackButtons.Spacing = isCompact ? 8 : 24;
        CurrentTrackPanel.ColumnDefinitions[0].Width = new GridLength(isCompact ? 48 : 56);
        RootGrid.ColumnDefinitions[0].Width = new GridLength(isCompact ? 1 : 275, GridUnitType.Star);
        RootGrid.ColumnDefinitions[1].Width = isCompact
            ? GridLength.Auto
            : new GridLength(396, GridUnitType.Star);
        RootGrid.ColumnDefinitions[2].Width = isCompact
            ? new GridLength(0)
            : new GridLength(235, GridUnitType.Star);
        RootGrid.ColumnSpacing = isCompact ? 0 : 24;
        PlayerSurface.Padding = isCompact
            ? new Thickness(12)
            : isTablet
                ? new Thickness(24, 24, 20, 24)
                : new Thickness(24, 24, 64, 24);

        if (DataContext is MusifyViewModel viewModel)
        {
            UpdatePlaybackIcon(viewModel.Player.IsPlaying);
        }
    }

    private void OnQueueClicked(object? sender, RoutedEventArgs eventArgs) => QueueRequested?.Invoke();

    private void OnCoverPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
    {
        if (eventArgs.InitialPressMouseButton != MouseButton.Left) return;
        NowPlayingRequested?.Invoke();
        eventArgs.Handled = true;
    }

    private void OnCoverKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key is not (Key.Enter or Key.Space)) return;
        NowPlayingRequested?.Invoke();
        eventArgs.Handled = true;
    }

    private void OnDataContextChanged(object? sender, EventArgs eventArgs)
    {
        ObserveViewModel();
    }

    private void ObserveViewModel()
    {
        StopObserving();
        _viewModel = DataContext as MusifyViewModel;
        if (_viewModel is null) return;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateIconStates();
    }

    private void StopObserving()
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(PlayerViewModel.CurrentTrack) or nameof(PlayerViewModel.IsPlaying) or nameof(PlayerViewModel.Volume) or nameof(PlayerViewModel.IsShuffle) or nameof(PlayerViewModel.IsRepeat)) UpdateIconStates();
    }

    private void UpdateIconStates()
    {
        if (_viewModel is null) return;
        UpdatePlaybackIcon(_viewModel.Player.IsPlaying);
        BindIconColor(ShuffleActionIcon, _viewModel.Player.IsShuffle);
        BindIconColor(RepeatActionIcon, _viewModel.Player.IsRepeat);
        VolumeIcon.Kind = _viewModel.Player.Volume <= 0 ? "VolumeOff" : _viewModel.Player.Volume <= 0.5 ? "VolumeDown" : "Volume";
    }

    private static void BindIconColor(MusifyIcon icon, bool accent)
    {
        var resource = accent ? "Musify.Brush.Icon.Accent" : "Musify.Brush.Icon.Secondary";
        if (icon.Tag as string == resource) return;
        icon.Tag = resource;
        icon.Bind(MusifyIcon.ForegroundProperty, icon.GetResourceObservable(resource));
    }

    private void UpdatePlaybackIcon(bool isPlaying) => PlaybackActionIcon.Kind = isPlaying ? "Pause" : "Play";
}
