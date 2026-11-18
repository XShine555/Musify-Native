using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Native.Shared.Components
{
    public partial class QueuePanel : UserControl
    {
        public event Action? CloseRequested;

        public QueuePanel()
        {
            InitializeComponent();
        }

        private void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();
    }
}
