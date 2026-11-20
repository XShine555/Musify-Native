using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    public partial class ConfirmationPanel : UserControl
    {
        public static readonly StyledProperty<string> MessageProperty =
            AvaloniaProperty.Register<ConfirmationPanel, string>(nameof(Message), string.Empty);

        public static readonly StyledProperty<bool> IsOpenProperty =
            AvaloniaProperty.Register<ConfirmationPanel, bool>(nameof(IsOpen));

        public static readonly StyledProperty<string> ConfirmLabelProperty =
            AvaloniaProperty.Register<ConfirmationPanel, string>(nameof(ConfirmLabel), "Delete");

        public static readonly StyledProperty<ICommand?> ConfirmCommandProperty =
            AvaloniaProperty.Register<ConfirmationPanel, ICommand?>(nameof(ConfirmCommand));

        public ConfirmationPanel()
        {
            InitializeComponent();
        }

        public string Message
        {
            get => GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public bool IsOpen
        {
            get => GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        public string ConfirmLabel
        {
            get => GetValue(ConfirmLabelProperty);
            set => SetValue(ConfirmLabelProperty, value);
        }

        // Null means the panel has no confirm action; the panel still closes on confirm.
        public ICommand? ConfirmCommand
        {
            get => GetValue(ConfirmCommandProperty);
            set => SetValue(ConfirmCommandProperty, value);
        }

        public event EventHandler? Confirmed;

        public event EventHandler? Cancelled;

        void OnConfirmClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            IsOpen = false;
            Confirmed?.Invoke(this, EventArgs.Empty);

            if (ConfirmCommand?.CanExecute(null) == true)
                ConfirmCommand.Execute(null);
        }

        void OnCancelClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            IsOpen = false;
            Cancelled?.Invoke(this, EventArgs.Empty);
        }
    }
}
