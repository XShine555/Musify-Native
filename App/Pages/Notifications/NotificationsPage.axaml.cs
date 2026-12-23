using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Notifications
{
    public partial class NotificationsPage : View<MusifyViewModel>
    {
        public NotificationsPage()
        {
            InitializeComponent();
            AttachedToVisualTree += (_, _) => ViewModel?.Notifications.LoadCommand.Execute(null);
        }

        public event Action? CloseRequested;

        void OnBackClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();
    }
}
