using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class PlayBackDeviceMenu : View<MusifyViewModel>
    {
        public PlayBackDeviceMenu()
        {
            InitializeComponent();
        }

        public event EventHandler? DeviceChosen;

        void OnDeviceClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.DataContext is PlayBackDeviceViewModel device)
                ViewModel?.Player.TransferPlayBackCommand.Execute(device);

            DeviceChosen?.Invoke(this, EventArgs.Empty);
        }
    }
}
