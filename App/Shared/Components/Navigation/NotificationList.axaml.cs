using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Navigation
{
    public partial class NotificationList : UserControl
    {
        public static readonly StyledProperty<double> MaxListHeightProperty =
            AvaloniaProperty.Register<NotificationList, double>(nameof(MaxListHeight), 400);

        public NotificationList() => InitializeComponent();

        public double MaxListHeight
        {
            get => GetValue(MaxListHeightProperty);
            set => SetValue(MaxListHeightProperty, value);
        }
    }
}
