using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Player;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class PlayBackDeviceMenu : UserControl
    {
        public PlayBackDeviceMenu()
        {
            InitializeComponent();
        }

        public event EventHandler? DeviceChosen;

        void OnDeviceClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.DataContext is PlayBackDeviceViewModel device
                && DataContext is PlayerViewModel player)
                player.TransferPlayBackCommand.Execute(device);

            DeviceChosen?.Invoke(this, EventArgs.Empty);
        }
    }
}
