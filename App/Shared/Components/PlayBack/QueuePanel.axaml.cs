using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Musify.Native.Shared.Components.PlayBack
{
    public partial class QueuePanel : UserControl
    {
        public event Action? CloseRequested;

        public QueuePanel()
        {
            InitializeComponent();
        }

        void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();
    }
}
