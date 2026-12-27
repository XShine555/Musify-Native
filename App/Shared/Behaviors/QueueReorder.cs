using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Musify.Native.Shared.Behaviors
{
    /// <summary>
    /// Starts the drag of a queue row. The handle starts it at once with any pointer. The rest of the row waits for the
    /// mouse to move, so that a click still plays the song, and leaves the finger to scroll the list.
    /// </summary>
    public static class QueueReorder
    {
        const double MouseDragThreshold = 6;

        public static readonly AttachedProperty<bool> IsHandleProperty =
            AvaloniaProperty.RegisterAttached<Control, Control, bool>("IsHandle");

        public static readonly AttachedProperty<bool> IsRowProperty =
            AvaloniaProperty.RegisterAttached<Control, Control, bool>("IsRow");

        static Point? _pressedAt;

        static QueueReorder()
        {
            IsHandleProperty.Changed.AddClassHandler<Control>(OnIsHandleChanged);
            IsRowProperty.Changed.AddClassHandler<Control>(OnIsRowChanged);
        }

        public static bool GetIsHandle(Control control) => control.GetValue(IsHandleProperty);

        public static void SetIsHandle(Control control, bool value) => control.SetValue(IsHandleProperty, value);

        public static bool GetIsRow(Control control) => control.GetValue(IsRowProperty);

        public static void SetIsRow(Control control, bool value) => control.SetValue(IsRowProperty, value);

        static void OnIsHandleChanged(Control handle, AvaloniaPropertyChangedEventArgs change)
        {
            handle.PointerPressed -= OnHandlePressed;

            if (change.GetNewValue<bool>())
                handle.PointerPressed += OnHandlePressed;
        }

        static void OnIsRowChanged(Control row, AvaloniaPropertyChangedEventArgs change)
        {
            row.RemoveHandler(InputElement.PointerPressedEvent, OnRowPressed);
            row.RemoveHandler(InputElement.PointerMovedEvent, OnRowMoved);
            row.RemoveHandler(InputElement.PointerReleasedEvent, OnRowReleased);

            if (!change.GetNewValue<bool>())
                return;

            // The row is a button, which takes the pointer events for itself after the tunnel.
            row.AddHandler(InputElement.PointerPressedEvent, OnRowPressed, RoutingStrategies.Tunnel);
            row.AddHandler(InputElement.PointerMovedEvent, OnRowMoved, RoutingStrategies.Tunnel);
            row.AddHandler(InputElement.PointerReleasedEvent, OnRowReleased, RoutingStrategies.Tunnel);
        }

        static void OnHandlePressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            if (sender is Control handle && QueueDrag.TryStart(handle, eventArgs, eventArgs.GetPosition(null)))
                eventArgs.Handled = true;
        }

        static void OnRowPressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            var isMouseDrag = eventArgs.Pointer.Type == PointerType.Mouse
                && eventArgs.GetCurrentPoint(null).Properties.IsLeftButtonPressed;

            _pressedAt = isMouseDrag ? eventArgs.GetPosition(null) : null;
        }

        static void OnRowMoved(object? sender, PointerEventArgs eventArgs)
        {
            if (sender is not Control row || !_pressedAt.HasValue)
                return;

            // The release never came, for example because another window took the focus.
            if (!eventArgs.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
            {
                _pressedAt = null;
                return;
            }

            var pressedAt = _pressedAt.Value;
            var distance = eventArgs.GetPosition(null) - pressedAt;
            if (Math.Abs(distance.X) < MouseDragThreshold && Math.Abs(distance.Y) < MouseDragThreshold)
                return;

            _pressedAt = null;
            if (QueueDrag.TryStart(row, eventArgs, pressedAt))
                eventArgs.Handled = true;
        }

        static void OnRowReleased(object? sender, PointerReleasedEventArgs eventArgs) => _pressedAt = null;
    }
}
