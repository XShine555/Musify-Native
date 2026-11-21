using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Musify.Native.Shared.Components
{
    public sealed class PlayBackRange : Slider
    {
        const double TrackHeight = 4;

        double? _pointerValue;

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

        static PlayBackRange() => AffectsRender<PlayBackRange>(
            ValueProperty, MinimumProperty, MaximumProperty, ThumbSizeProperty, TrackBackgroundProperty, ForegroundProperty);

        double ThumbRadius => Math.Min(ThumbSize, Bounds.Width) / 2;

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var width = Bounds.Width;
            var radius = ThumbRadius;
            var centerY = Bounds.Height / 2;
            var value = _pointerValue ?? Value;
            var ratio = Maximum > Minimum ? Math.Clamp((value - Minimum) / (Maximum - Minimum), 0, 1) : 0;
            var thumbCenterX = radius + ratio * (width - 2 * radius);
            var trackY = centerY - TrackHeight / 2;
            var trackRadius = TrackHeight / 2;

            context.DrawRectangle(TrackBackground, null, new Rect(0, trackY, width, TrackHeight), trackRadius, trackRadius);
            if (ratio > 0)
            {
                var filledWidth = ratio >= 1 ? width : thumbCenterX;
                context.DrawRectangle(Foreground, null, new Rect(0, trackY, filledWidth, TrackHeight), trackRadius, trackRadius);
            }

            if (radius > 0)
                context.DrawEllipse(Foreground, null, new Point(thumbCenterX, centerY), radius, radius);
        }

        public void AttachPointerInput(Action? commit)
        {
            var dragging = false;

            double ValueAt(PointerEventArgs eventArgs)
            {
                var radius = ThumbRadius;
                var ratio = Math.Clamp(
                    (eventArgs.GetPosition(this).X - radius) / Math.Max(1, Bounds.Width - 2 * radius),
                    0,
                    1);

                return Minimum + ratio * (Maximum - Minimum);
            }

            void UpdateValue(PointerEventArgs eventArgs)
            {
                var value = ValueAt(eventArgs);
                if (commit == null)
                {
                    SetCurrentValue(ValueProperty, value);
                    return;
                }

                _pointerValue = value;
                InvalidateVisual();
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

                var value = ValueAt(eventArgs);
                dragging = false;
                _pointerValue = null;
                SetCurrentValue(ValueProperty, value);
                InvalidateVisual();
                eventArgs.Pointer.Capture(null);
                commit?.Invoke();
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            PointerCaptureLost += (_, _) =>
            {
                dragging = false;
                if (!_pointerValue.HasValue)
                    return;

                _pointerValue = null;
                InvalidateVisual();
            };
        }
    }
}
