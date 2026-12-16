using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Library
{
    public partial class LibraryPage : View<LibraryViewModel>
    {
        public event Action<NativeRoute>? PageRequested;

        public LibraryPage()
        {
            InitializeComponent();
        }

        void OnShortcutClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is NativeRoute page)
                PageRequested?.Invoke(page);
        }
    }
}
