using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Musify.Native.Shared.Behaviors
{
    public sealed class PressFeedback
    {
        public const string PressedClass = "pressed";

        public static readonly AttachedProperty<bool> IsTrackedProperty =
            AvaloniaProperty.RegisterAttached<PressFeedback, Control, bool>("IsTracked");

        static PressFeedback()
        {
            IsTrackedProperty.Changed.AddClassHandler<Control>(OnIsTrackedChanged);
        }

        public static bool GetIsTracked(Control control) => control.GetValue(IsTrackedProperty);

        public static void SetIsTracked(Control control, bool value) => control.SetValue(IsTrackedProperty, value);

        static void OnIsTrackedChanged(Control control, AvaloniaPropertyChangedEventArgs change)
        {
            control.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            control.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerEnded);
            control.PointerCaptureLost -= OnPointerEnded;
            control.PointerExited -= OnPointerEnded;
            control.Classes.Set(PressedClass, false);

            if (!change.GetNewValue<bool>())
                return;

            control.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Bubble, true);
            control.AddHandler(InputElement.PointerReleasedEvent, OnPointerEnded, RoutingStrategies.Bubble, true);
            control.PointerCaptureLost += OnPointerEnded;
            control.PointerExited += OnPointerEnded;
        }

        static void OnPointerPressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            if (sender is not Control control)
                return;

            if (eventArgs.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) != null)
                return;

            control.Classes.Set(PressedClass, true);
        }

        static void OnPointerEnded(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Control control)
                control.Classes.Set(PressedClass, false);
        }
    }
}
