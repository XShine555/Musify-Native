using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // Gives its child the width it is offered and the height that keeps the aspect ratio, so a cover follows the width
    // of the card it sits in. AspectRatio is width divided by height.
    public sealed class AspectRatioBox : Decorator
    {
        public static readonly StyledProperty<double> AspectRatioProperty =
            AvaloniaProperty.Register<AspectRatioBox, double>(nameof(AspectRatio), 1);

        static AspectRatioBox()
        {
            AffectsMeasure<AspectRatioBox>(AspectRatioProperty);
        }

        public double AspectRatio
        {
            get => GetValue(AspectRatioProperty);
            set => SetValue(AspectRatioProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Child == null || double.IsInfinity(availableSize.Width) || AspectRatio <= 0)
                return default;

            var size = new Size(availableSize.Width, availableSize.Width / AspectRatio);
            Child.Measure(size);

            return size;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Child != null && AspectRatio > 0)
                Child.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Width / AspectRatio));

            return finalSize;
        }
    }
}
