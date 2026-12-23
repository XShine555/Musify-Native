using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.ViewModels;
using Musify.Native.Core.Localization;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class PlayBackDeviceButton : UserControl
    {
        MusifyViewModel? _observedViewModel;

        bool _isFlyoutOpen;

        public PlayBackDeviceButton()
        {
            InitializeComponent();
            if (DeviceButton.Flyout is PopupFlyoutBase flyout)
                MenuExitMotion.Attach(flyout);

            DataContextChanged += (_, _) => ObserveViewModel();
            DetachedFromVisualTree += (_, _) => StopObserving();
        }

        void ObserveViewModel()
        {
            StopObserving();
            if (DataContext is not MusifyViewModel viewModel)
                return;

            _observedViewModel = viewModel;
            viewModel.Player.PropertyChanged += OnPlayerPropertyChanged;
            UpdateTone();
        }

        void StopObserving()
        {
            if (_observedViewModel != null)
                _observedViewModel.Player.PropertyChanged -= OnPlayerPropertyChanged;

            _observedViewModel = null;
        }

        void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName is nameof(PlayerViewModel.HasActiveDevice) or nameof(PlayerViewModel.IsPlayBackOwnedByThisDevice))
                UpdateTone();
        }

        void OnDeviceFlyoutOpening(object? sender, EventArgs eventArgs)
        {
            if (OptionSheet.IsPhoneWidth(this) && eventArgs is CancelEventArgs cancel && _observedViewModel != null)
            {
                cancel.Cancel = true;
                _observedViewModel.Player.RefreshDevicesCommand.Execute(null);
                ShowDeviceSheet(_observedViewModel.Player);
                return;
            }

            _isFlyoutOpen = true;
            UpdateTone();
            _observedViewModel?.Player.RefreshDevicesCommand.Execute(null);
        }

        void ShowDeviceSheet(PlayerViewModel player)
        {
            var actions = player.OtherDevices
                .Select(device => new SheetAction(
                    device.Name,
                    device.Icon,
                    true,
                    () => player.TransferPlayBackCommand.Execute(device)))
                .ToArray();
            if (actions.Length == 0)
                actions = [new SheetAction(UiText.NoOtherDevicesAvailable, null, false, null)];

            OptionSheet.ShowActionList(DeviceButton, UiText.ConnectToADevice, actions);
        }

        void OnDeviceFlyoutClosed(object? sender, EventArgs eventArgs)
        {
            _isFlyoutOpen = false;
            UpdateTone();
        }

        void OnDeviceClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button { DataContext: PlayBackDeviceViewModel device })
                _observedViewModel?.Player.TransferPlayBackCommand.Execute(device);

            DeviceButton.Flyout?.Hide();
        }

        void UpdateTone()
        {
            var player = _observedViewModel?.Player;
            var isHost = player != null && player.HasActiveDevice && player.IsPlayBackOwnedByThisDevice;
            DeviceActionIcon.SetTone(_isFlyoutOpen || isHost ? IconTone.Accent : IconTone.Secondary);
        }
    }
}
