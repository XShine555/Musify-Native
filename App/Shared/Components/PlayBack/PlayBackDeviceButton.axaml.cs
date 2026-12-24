using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class PlayBackDeviceButton : UserControl
    {
        PlayerViewModel? _player;

        bool _isFlyoutOpen;

        public PlayBackDeviceButton()
        {
            InitializeComponent();
            if (DeviceButton.Flyout is PopupFlyoutBase flyout)
                MenuExitMotion.Attach(flyout);

            DataContextChanged += (_, _) => ObservePlayer();
            DetachedFromVisualTree += (_, _) => StopObserving();
        }

        void ObservePlayer()
        {
            StopObserving();
            if (DataContext is not PlayerViewModel player)
                return;

            _player = player;
            player.PropertyChanged += OnPlayerPropertyChanged;
            UpdateTone();
        }

        void StopObserving()
        {
            if (_player != null)
                _player.PropertyChanged -= OnPlayerPropertyChanged;

            _player = null;
        }

        void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(PlayerViewModel.HasActiveDevice)
                || eventArgs.PropertyName == nameof(PlayerViewModel.IsPlayBackOwnedByThisDevice))
                UpdateTone();
        }

        void OnDeviceFlyoutOpening(object? sender, EventArgs eventArgs)
        {
            if (ViewportClasses.IsPhone(this) && eventArgs is CancelEventArgs cancel && _player != null)
            {
                cancel.Cancel = true;
                _player.RefreshDevicesCommand.Execute(null);
                ShowDeviceSheet(_player);
                return;
            }

            _isFlyoutOpen = true;
            UpdateTone();
            _player?.RefreshDevicesCommand.Execute(null);
        }

        void ShowDeviceSheet(PlayerViewModel player)
        {
            var actions = player.OtherDevices
                .Select(device => MenuAction.Create(
                    device.Name,
                    device.Icon,
                    isEnabled: true,
                    () => player.TransferPlayBackCommand.Execute(device)))
                .ToArray();
            if (actions.Length == 0)
                actions = [MenuAction.Unavailable(UiText.NoOtherDevicesAvailable, IconKind.Unknown)];

            OptionSheet.ShowActionList(DeviceButton, UiText.ConnectToADevice, actions);
        }

        void OnDeviceFlyoutClosed(object? sender, EventArgs eventArgs)
        {
            _isFlyoutOpen = false;
            UpdateTone();
        }

        void OnDeviceChosen(object? sender, EventArgs eventArgs) => DeviceButton.Flyout?.Hide();

        void UpdateTone()
        {
            var player = _player;
            var isHost = player != null && player.HasActiveDevice && player.IsPlayBackOwnedByThisDevice;
            DeviceActionIcon.SetTone(_isFlyoutOpen || isHost ? IconTone.Accent : IconTone.Secondary);
        }
    }
}
