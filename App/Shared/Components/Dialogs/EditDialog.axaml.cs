using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Dialogs
{
    public partial class EditDialog : UserControl
    {
        public static readonly StyledProperty<string> TitleProperty =
            AvaloniaProperty.Register<EditDialog, string>(nameof(Title), string.Empty);

        public static readonly StyledProperty<Control?> FieldsProperty =
            AvaloniaProperty.Register<EditDialog, Control?>(nameof(Fields));

        public static readonly StyledProperty<Control?> ActionsProperty =
            AvaloniaProperty.Register<EditDialog, Control?>(nameof(Actions));

        public static readonly StyledProperty<Control?> DestructiveActionProperty =
            AvaloniaProperty.Register<EditDialog, Control?>(nameof(DestructiveAction));

        public static readonly StyledProperty<ICommand?> CloseCommandProperty =
            AvaloniaProperty.Register<EditDialog, ICommand?>(nameof(CloseCommand));

        public static readonly StyledProperty<bool> IsBusyProperty =
            AvaloniaProperty.Register<EditDialog, bool>(nameof(IsBusy));

        Control? _previousFocus;

        public EditDialog()
        {
            InitializeComponent();
            AttachedToVisualTree += (_, _) => UpdateFocus(IsVisible);
            DetachedFromVisualTree += (_, _) => UpdateFocus(isOpen: false);
        }

        public string Title
        {
            get => GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public Control? Fields
        {
            get => GetValue(FieldsProperty);
            set => SetValue(FieldsProperty, value);
        }

        public Control? Actions
        {
            get => GetValue(ActionsProperty);
            set => SetValue(ActionsProperty, value);
        }

        public Control? DestructiveAction
        {
            get => GetValue(DestructiveActionProperty);
            set => SetValue(DestructiveActionProperty, value);
        }

        public ICommand? CloseCommand
        {
            get => GetValue(CloseCommandProperty);
            set => SetValue(CloseCommandProperty, value);
        }

        public bool IsBusy
        {
            get => GetValue(IsBusyProperty);
            set => SetValue(IsBusyProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == IsVisibleProperty && this.IsAttachedToVisualTree())
                UpdateFocus(IsVisible);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Key != Key.Escape)
                return;

            e.Handled = true;
            TryClose();
        }

        void UpdateFocus(bool isOpen)
        {
            if (isOpen)
            {
                _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control focused ? focused : null;
                Dispatcher.UIThread.Post(() =>
                {
                    if (IsEffectivelyVisible)
                        FocusInitialElement();
                }, DispatcherPriority.Input);
                return;
            }

            var previous = _previousFocus;
            _previousFocus = null;
            if (previous != null)
                Dispatcher.UIThread.Post(() =>
                {
                    if (previous.IsEffectivelyVisible)
                        previous.Focus();
                }, DispatcherPriority.Input);
        }

        void FocusInitialElement()
        {
            if (ViewportClasses.IsPhone(this))
            {
                DialogCard.Focus();
                return;
            }

            FieldsHost.GetVisualDescendants().OfType<TextBox>()
                .FirstOrDefault(field => field.IsEffectivelyVisible && field.IsEffectivelyEnabled)?.Focus();
        }

        void OnCloseClicked(object? sender, RoutedEventArgs e) => TryClose();

        void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                TryClose();
        }

        void TryClose()
        {
            if (!IsBusy && CloseCommand?.CanExecute(null) == true)
                CloseCommand.Execute(null);
        }
    }
}
