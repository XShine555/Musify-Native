using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Musify.Native.Pages.Admin.Common
{
    public partial class AdminFailureModal : UserControl
    {
        public AdminFailureModal()
        {
            InitializeComponent();
            KeyDown += OnKeyDown;
        }

        protected override void OnLoaded(RoutedEventArgs eventArgs)
        {
            base.OnLoaded(eventArgs);
            DismissButton.Focus();
        }

        void OnKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Escape)
                return;

            eventArgs.Handled = true;
            DismissButton.Command?.Execute(null);
        }
    }
}
