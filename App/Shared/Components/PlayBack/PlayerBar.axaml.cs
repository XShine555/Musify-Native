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
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class PlayerBar : View<MusifyViewModel>
    {
        public static readonly StyledProperty<bool> IsQueueActiveProperty =
            AvaloniaProperty.Register<PlayerBar, bool>(nameof(IsQueueActive));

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

            ProgressSlider.AttachPointerInput(() => ViewModel?.Player.SeekCommand.Execute(null));
            VolumeSlider.AttachPointerInput(null);
            ProgressSlider.KeyUp += (_, _) => ViewModel?.Player.SeekCommand.Execute(null);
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
            var isHost = player != null && player.HasActiveDevice && player.IsPlayBackOwnedByThisDevice;

            DeviceActionIcon.SetTone(ToTone(_isDeviceFlyoutOpen || isHost));
        }

        void OnDeviceClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.DataContext is PlayBackDeviceViewModel device)
                ViewModel?.Player.TransferPlayBackCommand.Execute(device);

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
            if (propertyName == nameof(PlayerViewModel.CurrentTrack)
                || propertyName == nameof(PlayerViewModel.IsPlaying)
                || propertyName == nameof(PlayerViewModel.Volume)
                || propertyName == nameof(PlayerViewModel.IsMuted)
                || propertyName == nameof(PlayerViewModel.IsShuffle)
                || propertyName == nameof(PlayerViewModel.IsRepeat)
                || propertyName == nameof(PlayerViewModel.HasActiveDevice)
                || propertyName == nameof(PlayerViewModel.IsPlayBackOwnedByThisDevice))
                UpdateIconStates();
        }

        void UpdateIconStates()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            UpdatePlayBackIcon(viewModel.Player.IsPlaying);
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

        void UpdatePlayBackIcon(bool isPlaying) => PlayBackActionIcon.Kind = isPlaying ? "Pause" : "Play";
    }
}
