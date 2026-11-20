using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Musify.Native.Shared.Components
{
    public sealed class PlayBackRange : Slider
    {
        public static readonly StyledProperty<double> ThumbSizeProperty =
            AvaloniaProperty.Register<PlayBackRange, double>(nameof(ThumbSize), 12);

        public double ThumbSize
        {
            get => GetValue(ThumbSizeProperty);
            set => SetValue(ThumbSizeProperty, value);
        }

        public static readonly StyledProperty<IBrush?> TrackBackgroundProperty =
            AvaloniaProperty.Register<PlayBackRange, IBrush?>(nameof(TrackBackground));

        public IBrush? TrackBackground
        {
            get => GetValue(TrackBackgroundProperty);
            set => SetValue(TrackBackgroundProperty, value);
        }

        public void AttachPointerInput(Action? commit)
        {
            var dragging = false;

            void UpdateValue(PointerEventArgs eventArgs)
            {
                var ratio = Math.Clamp(
                    (eventArgs.GetPosition(this).X - ThumbSize / 2) / Math.Max(1, Bounds.Width - ThumbSize),
                    0,
                    1);
                Value = Minimum + ratio * (Maximum - Minimum);
            }

            AddHandler(PointerPressedEvent, (_, eventArgs) =>
            {
                if (!IsEnabled
                    || eventArgs.Pointer.Type == PointerType.Mouse
                    && !eventArgs.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                    return;

                dragging = true;
                eventArgs.Pointer.Capture(this);
                UpdateValue(eventArgs);
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            AddHandler(PointerMovedEvent, (_, eventArgs) =>
            {
                if (!dragging)
                    return;

                UpdateValue(eventArgs);
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            AddHandler(PointerReleasedEvent, (_, eventArgs) =>
            {
                if (!dragging)
                    return;

                UpdateValue(eventArgs);
                dragging = false;
                eventArgs.Pointer.Capture(null);
                commit?.Invoke();
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            PointerCaptureLost += (_, _) => dragging = false;
        }
    }
}
