using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Musify.Native.Shared.Components.Layout
{
    // Lays out a main child and an aside child. When both fit in one row the aside child sits at the right edge;
    // otherwise it wraps below the main child, left-aligned, after Spacing.
    public sealed class WrapAsidePanel : Panel
    {
        public static readonly StyledProperty<double> SpacingProperty =
            AvaloniaProperty.Register<WrapAsidePanel, double>(nameof(Spacing));

        static WrapAsidePanel()
        {
            AffectsMeasure<WrapAsidePanel>(SpacingProperty);
        }

        public double Spacing
        {
            get => GetValue(SpacingProperty);
            set => SetValue(SpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count < 2)
                return Children.Count == 1 ? MeasureSingle(availableSize) : default;

            var main = Children[0];
            var aside = Children[1];
            main.Measure(new Size(availableSize.Width, availableSize.Height));
            aside.Measure(new Size(availableSize.Width, availableSize.Height));

            if (FitsInOneRow(availableSize.Width))
            {
                return new Size(
                    main.DesiredSize.Width + Spacing + aside.DesiredSize.Width,
                    Math.Max(main.DesiredSize.Height, aside.DesiredSize.Height));
            }

            return new Size(
                Math.Max(main.DesiredSize.Width, aside.DesiredSize.Width),
                main.DesiredSize.Height + Spacing + aside.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count < 2)
            {
                if (Children.Count == 1)
                    Children[0].Arrange(new Rect(finalSize));

                return finalSize;
            }

            var main = Children[0];
            var aside = Children[1];

            if (FitsInOneRow(finalSize.Width))
            {
                main.Arrange(new Rect(0, 0, finalSize.Width - aside.DesiredSize.Width - Spacing, finalSize.Height));
                aside.Arrange(new Rect(
                    finalSize.Width - aside.DesiredSize.Width,
                    (finalSize.Height - aside.DesiredSize.Height) / 2,
                    aside.DesiredSize.Width,
                    aside.DesiredSize.Height));
            }
            else
            {
                main.Arrange(new Rect(0, 0, finalSize.Width, main.DesiredSize.Height));
                aside.Arrange(new Rect(
                    0,
                    main.DesiredSize.Height + Spacing,
                    aside.DesiredSize.Width,
                    aside.DesiredSize.Height));
            }

            return finalSize;
        }

        bool FitsInOneRow(double width) =>
            double.IsInfinity(width)
            || Children[0].DesiredSize.Width + Spacing + Children[1].DesiredSize.Width <= width;

        Size MeasureSingle(Size availableSize)
        {
            Children[0].Measure(availableSize);

            return Children[0].DesiredSize;
        }
    }
}
