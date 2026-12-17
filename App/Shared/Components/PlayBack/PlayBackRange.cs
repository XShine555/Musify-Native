using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.PlayBack
{
    public sealed class PlayBackRange : Slider
    {
        const double TrackHeight = 4;

        double? _pointerValue;

        bool _isDragging;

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

        public static readonly StyledProperty<bool> IsValueAnimatedProperty =
            AvaloniaProperty.Register<PlayBackRange, bool>(nameof(IsValueAnimated));

        public static readonly StyledProperty<double> DisplayValueProperty =
            AvaloniaProperty.Register<PlayBackRange, double>(nameof(DisplayValue));

        // Mirrors the web progress bar: value changes glide over 250ms, while dragging follows the pointer.
        public bool IsValueAnimated
        {
            get => GetValue(IsValueAnimatedProperty);
            set => SetValue(IsValueAnimatedProperty, value);
        }

        double DisplayValue => GetValue(DisplayValueProperty);

        static PlayBackRange() => AffectsRender<PlayBackRange>(
            ValueProperty,
            MinimumProperty,
            MaximumProperty,
            ThumbSizeProperty,
            TrackBackgroundProperty,
            ForegroundProperty,
            DisplayValueProperty);

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsValueAnimatedProperty)
            {
                Transitions = IsValueAnimated && MotionSettings.IsEnabled
                    ? new Transitions
                    {
                        new DoubleTransition
                        {
                            Property = DisplayValueProperty,
                            Duration = TimeSpan.FromMilliseconds(250),
                            Easing = new LinearEasing()
                        }
                    }
                    : null;
                SetValue(DisplayValueProperty, Value);
            }
            else if (change.Property == ValueProperty && IsValueAnimated)
            {
                if (_isDragging)
                    SetDisplayValueWithoutTransition(Value);
                else
                    SetValue(DisplayValueProperty, Value);
            }
        }

        // A drag, and the release that ends it, must not glide from the pre-drag value: the thumb would snap back
        // and then move forward again.
        void SetDisplayValueWithoutTransition(double value)
        {
            if (!IsValueAnimated)
                return;

            var transitions = Transitions;
            Transitions = null;
            SetValue(DisplayValueProperty, value);
            Transitions = transitions;
        }

        double ThumbRadius => Math.Min(ThumbSize, Bounds.Width) / 2;

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var width = Bounds.Width;
            var radius = ThumbRadius;
            var centerY = Bounds.Height / 2;
            var value = _pointerValue ?? (IsValueAnimated ? DisplayValue : Value);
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
                SetDisplayValueWithoutTransition(value);
                InvalidateVisual();
            }

            AddHandler(PointerPressedEvent, (_, eventArgs) =>
            {
                if (!IsEnabled
                    || eventArgs.Pointer.Type == PointerType.Mouse
                    && !eventArgs.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                    return;

                _isDragging = true;
                eventArgs.Pointer.Capture(this);
                UpdateValue(eventArgs);
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            AddHandler(PointerMovedEvent, (_, eventArgs) =>
            {
                if (!_isDragging)
                    return;

                UpdateValue(eventArgs);
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            AddHandler(PointerReleasedEvent, (_, eventArgs) =>
            {
                if (!_isDragging)
                    return;

                var value = ValueAt(eventArgs);
                SetDisplayValueWithoutTransition(value);
                _isDragging = false;
                _pointerValue = null;
                SetCurrentValue(ValueProperty, value);
                InvalidateVisual();
                eventArgs.Pointer.Capture(null);
                commit?.Invoke();
                eventArgs.Handled = true;
            }, RoutingStrategies.Tunnel, handledEventsToo: true);

            PointerCaptureLost += (_, _) =>
            {
                _isDragging = false;
                if (!_pointerValue.HasValue)
                    return;

                _pointerValue = null;
                InvalidateVisual();
            };
        }
    }
}
