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
        public static readonly StyledProperty<bool> IsQueueActiveProperty =
            AvaloniaProperty.Register<PlayerBar, bool>(nameof(IsQueueActive));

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

            ProgressSlider.AttachPointerInput(() => ViewModel?.Player.SeekCommand.Execute(null));
            VolumeSlider.AttachPointerInput(null);
            ProgressSlider.KeyUp += (_, _) => ViewModel?.Player.SeekCommand.Execute(null);

            PlayerSurface.Classes.CollectionChanged += (_, _) => ApplyGridDefinitions();
            ApplyGridDefinitions();
        }

        void ApplyGridDefinitions()
        {
            var isCompact = PlayerSurface.Classes.Contains(ViewportClasses.NarrowClass);
            var isSignedIn = ViewModel != null && ViewModel.Account.IsSignedIn;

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
        }

        void SetColumn(int column, GridLength width, double maximumWidth)
        {
            var definition = RootGrid.ColumnDefinitions[column];
            definition.Width = width;
            definition.MaxWidth = maximumWidth;
        }

        // Set by the shell while the queue is docked beside the page.
        public bool IsQueueActive
        {
            get => GetValue(IsQueueActiveProperty);
            set => SetValue(IsQueueActiveProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsQueueActiveProperty)
                QueueActionIcon.SetTone(ToTone(IsQueueActive));
        }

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

            _observedViewModel.Player.PropertyChanged += OnPlayerPropertyChanged;
            UpdateIconStates();
            ApplyGridDefinitions();
        }

        void StopObserving()
        {
            if (_observedViewModel != null)
                _observedViewModel.Player.PropertyChanged -= OnPlayerPropertyChanged;
            _observedViewModel = null;
        }

        void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            var propertyName = eventArgs.PropertyName;
            if (propertyName == nameof(PlayerViewModel.IsSignedIn))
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
