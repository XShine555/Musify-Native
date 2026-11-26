using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components
{
    public partial class PlayerBar : View<MusifyViewModel>
    {
        // Flex bases of the web player footer groups, and the footer gap between them.
        const double TrackBasisWidth = 275;

        const double PlaybackBasisWidth = 396;

        const double DeviceBasisWidth = 235;

        const double SignedOutDeviceBasisWidth = 152;

        const double GroupGapWidth = 24;

        const int TrackColumn = 0;

        const int LeadingGapColumn = 1;

        const int PlaybackColumn = 2;

        const int TrailingGapColumn = 3;

        const int DeviceColumn = 4;

        MusifyViewModel? _observedViewModel;

        bool _isDeviceFlyoutOpen;

        public event Action? QueueRequested;

        public event Action? NowPlayingRequested;

        public PlayerBar()
        {
            InitializeComponent();
            if (DeviceButton.Flyout is PopupFlyoutBase deviceFlyout)
                MenuExitMotion.Attach(deviceFlyout);

            DataContextChanged += OnDataContextChanged;
            AttachedToVisualTree += (_, _) => ObserveViewModel();
            DetachedFromVisualTree += (_, _) => StopObserving();

            // Tunnel so the trace sees the release before the button handles it and raises the command.
            PlayButton.AddHandler(PointerReleasedEvent, OnPlayButtonPointerReleased, RoutingStrategies.Tunnel);

            ProgressSlider.AttachPointerInput(() => ViewModel?.Player.SeekCommand.Execute(null));
            VolumeSlider.AttachPointerInput(null);
            ProgressSlider.KeyUp += (_, _) => ViewModel?.Player.SeekCommand.Execute(null);

            PlayerSurface.Classes.CollectionChanged += (_, _) => ApplyGridDefinitions();
            ApplyGridDefinitions();
        }

        // Input timestamps are OS tick counts, so the comparison uses the same clock. Wraps every 49 days, hence uint.
        void OnPlayButtonPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            var queuedMilliseconds = unchecked((uint)Environment.TickCount64 - (uint)eventArgs.Timestamp);
            ViewModel?.Player.TracePlayPauseInput(TimeSpan.FromMilliseconds(queuedMilliseconds));
        }

        void ApplyGridDefinitions()
        {
            var isCompact = PlayerSurface.Classes.Contains(ViewPortClasses.NarrowClass);
            var isSignedIn = ViewModel != null && ViewModel.IsSignedIn;

            if (isCompact)
            {
                SetColumn(TrackColumn, new GridLength(1, GridUnitType.Star), maximumWidth: double.PositiveInfinity);
                SetColumn(LeadingGapColumn, new GridLength(0), maximumWidth: double.PositiveInfinity);
                SetColumn(PlaybackColumn, GridLength.Auto, maximumWidth: double.PositiveInfinity);
                SetColumn(TrailingGapColumn, new GridLength(0), maximumWidth: double.PositiveInfinity);
                SetColumn(DeviceColumn, new GridLength(0), maximumWidth: double.PositiveInfinity);
                RootGrid.ColumnDefinitions[LeadingGapColumn].MinWidth = 0;
                RootGrid.ColumnDefinitions[TrailingGapColumn].MinWidth = 0;
            }
            else
            {
                var deviceWidth = isSignedIn ? DeviceBasisWidth : SignedOutDeviceBasisWidth;
                SetColumn(TrackColumn, new GridLength(TrackBasisWidth, GridUnitType.Star), TrackBasisWidth);
                SetColumn(LeadingGapColumn, new GridLength(1, GridUnitType.Star), maximumWidth: double.PositiveInfinity);
                SetColumn(PlaybackColumn, new GridLength(PlaybackBasisWidth, GridUnitType.Star), PlaybackBasisWidth);
                SetColumn(TrailingGapColumn, new GridLength(1, GridUnitType.Star), maximumWidth: double.PositiveInfinity);
                SetColumn(DeviceColumn, new GridLength(deviceWidth, GridUnitType.Star), deviceWidth);
                RootGrid.ColumnDefinitions[LeadingGapColumn].MinWidth = GroupGapWidth;
                RootGrid.ColumnDefinitions[TrailingGapColumn].MinWidth = GroupGapWidth;
            }

            CurrentTrackPanel.ColumnDefinitions[0].Width = new GridLength(isCompact ? 48 : 56);
            CurrentTrackPanel.ColumnDefinitions[1].Width = isCompact
                ? new GridLength(1, GridUnitType.Star)
                : GridLength.Auto;

            PlaybackPanel.RowDefinitions[0].Height = new GridLength(isCompact ? 48 : 40);
            PlaybackPanel.RowDefinitions[1].Height = new GridLength(isCompact ? 0 : 14);
        }

        void SetColumn(int column, GridLength width, double maximumWidth)
        {
            var definition = RootGrid.ColumnDefinitions[column];
            definition.Width = width;
            definition.MaxWidth = maximumWidth;
        }

        public void SetQueueActive(bool isActive) => QueueActionIcon.SetTone(ToTone(isActive));

        void OnDeviceFlyoutOpening(object? sender, EventArgs eventArgs)
        {
            _isDeviceFlyoutOpen = true;
            UpdateDeviceTone();
            ViewModel?.Player.RefreshDevicesCommand.Execute(null);
        }

        void OnDeviceFlyoutClosed(object? sender, EventArgs eventArgs)
        {
            _isDeviceFlyoutOpen = false;
            UpdateDeviceTone();
        }

        void UpdateDeviceTone()
        {
            var player = ViewModel?.Player;
            var isHost = player != null && player.HasActiveDevice && player.IsPlaybackOwnedByThisDevice;

            DeviceActionIcon.SetTone(ToTone(_isDeviceFlyoutOpen || isHost));
        }

        void OnDeviceClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.DataContext is PlaybackDeviceViewModel device)
                ViewModel?.Player.TransferPlaybackCommand.Execute(device);

            DeviceButton.Flyout?.Hide();
        }

        void OnQueueClicked(object? sender, RoutedEventArgs eventArgs) => QueueRequested?.Invoke();

        void OnCoverPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (eventArgs.InitialPressMouseButton != MouseButton.Left)
                return;

            NowPlayingRequested?.Invoke();
            eventArgs.Handled = true;
        }

        void OnCoverKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Enter && eventArgs.Key != Key.Space)
                return;

            NowPlayingRequested?.Invoke();
            eventArgs.Handled = true;
        }

        void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            ObserveViewModel();
        }

        void ObserveViewModel()
        {
            StopObserving();
            _observedViewModel = ViewModel;

            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateIconStates();
            ApplyGridDefinitions();
        }

        void StopObserving()
        {
            if (_observedViewModel != null)
                _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _observedViewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            var propertyName = eventArgs.PropertyName;
            if (propertyName == nameof(MusifyViewModel.IsSignedIn))
                ApplyGridDefinitions();

            if (propertyName == nameof(PlayerViewModel.CurrentTrack)
                || propertyName == nameof(PlayerViewModel.IsPlaying)
                || propertyName == nameof(PlayerViewModel.Volume)
                || propertyName == nameof(PlayerViewModel.IsMuted)
                || propertyName == nameof(PlayerViewModel.IsShuffle)
                || propertyName == nameof(PlayerViewModel.IsRepeat)
                || propertyName == nameof(PlayerViewModel.HasActiveDevice)
                || propertyName == nameof(PlayerViewModel.IsPlaybackOwnedByThisDevice))
                UpdateIconStates();
        }

        void UpdateIconStates()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            UpdatePlaybackIcon(viewModel.Player.IsPlaying);
            ShuffleActionIcon.SetTone(ToTone(viewModel.Player.IsShuffle));
            RepeatActionIcon.SetTone(ToTone(viewModel.Player.IsRepeat));
            UpdateDeviceTone();
            UpdateVolumeIcon(viewModel.Player.IsMuted, viewModel.Player.Volume);
        }

        void UpdateVolumeIcon(bool isMuted, double volume)
        {
            if (isMuted || volume <= 0)
                VolumeIcon.Kind = "VolumeOff";
            else
                VolumeIcon.Kind = volume <= 0.5 ? "VolumeDown" : "Volume";

            var label = isMuted ? UiText.Unmute : UiText.Mute;
            ToolTip.SetTip(MuteButton, label);
            AutomationProperties.SetName(MuteButton, label);
        }

        static IconTone ToTone(bool accent) => accent ? IconTone.Accent : IconTone.Secondary;

        void UpdatePlaybackIcon(bool isPlaying) => PlaybackActionIcon.Kind = isPlaying ? "Pause" : "Play";
    }
}
