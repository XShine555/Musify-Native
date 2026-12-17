using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Musify.Native.Pages.Admin.Common
{
    public partial class AdminDeleteConfirmation : UserControl
    {
        public AdminDeleteConfirmation()
        {
            InitializeComponent();
            KeyDown += OnKeyDown;
        }

        protected override void OnLoaded(RoutedEventArgs eventArgs)
        {
            base.OnLoaded(eventArgs);
            ReasonField.FindDescendantOfType<TextBox>()?.Focus();
        }

        void OnKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Escape || !CancelButton.IsEffectivelyEnabled)
                return;

            eventArgs.Handled = true;
            CancelButton.Command?.Execute(null);
        }
    }
}
