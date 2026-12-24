using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Notifications;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Notifications
{
    public partial class NotificationsPage : View<NotificationsViewModel>
    {
        public NotificationsPage()
        {
            InitializeComponent();
            AttachedToVisualTree += (_, _) => ViewModel?.LoadCommand.Execute(null);
        }

        public event Action? CloseRequested;

        void OnBackClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();
    }
}
