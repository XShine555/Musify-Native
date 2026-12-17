using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // Lays out two children in one row: the leading child keeps its natural width, up to LeadingMaxWidth, and the
    // trailing child, right-aligned, takes the space that is left, between TrailingMinWidth and TrailingMaxWidth.
    // When the row is too narrow for both, the leading child gives way until the trailing child is at its minimum.
    public sealed class LeadingPriorityPanel : Panel
    {
        public static readonly StyledProperty<double> LeadingMaxWidthProperty =
            AvaloniaProperty.Register<LeadingPriorityPanel, double>(
                nameof(LeadingMaxWidth),
                double.PositiveInfinity);

        public static readonly StyledProperty<double> TrailingMinWidthProperty =
            AvaloniaProperty.Register<LeadingPriorityPanel, double>(nameof(TrailingMinWidth));

        public static readonly StyledProperty<double> TrailingMaxWidthProperty =
            AvaloniaProperty.Register<LeadingPriorityPanel, double>(
                nameof(TrailingMaxWidth),
                double.PositiveInfinity);

        public static readonly StyledProperty<double> SpacingProperty =
            AvaloniaProperty.Register<LeadingPriorityPanel, double>(nameof(Spacing));

        static LeadingPriorityPanel()
        {
            AffectsMeasure<LeadingPriorityPanel>(
                LeadingMaxWidthProperty,
                TrailingMinWidthProperty,
                TrailingMaxWidthProperty,
                SpacingProperty);
        }

        public double LeadingMaxWidth
        {
            get => GetValue(LeadingMaxWidthProperty);
            set => SetValue(LeadingMaxWidthProperty, value);
        }

        public double TrailingMinWidth
        {
            get => GetValue(TrailingMinWidthProperty);
            set => SetValue(TrailingMinWidthProperty, value);
        }

        public double TrailingMaxWidth
        {
            get => GetValue(TrailingMaxWidthProperty);
            set => SetValue(TrailingMaxWidthProperty, value);
        }

        public double Spacing
        {
            get => GetValue(SpacingProperty);
            set => SetValue(SpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count < 2)
                return default;

            var leading = Children[0];
            var trailing = Children[1];

            leading.Measure(new Size(LeadingMaxWidth, availableSize.Height));
            var trailingWidth = ResolveTrailingWidth(availableSize.Width, leading.DesiredSize.Width);
            trailing.Measure(new Size(trailingWidth, availableSize.Height));

            var width = double.IsInfinity(availableSize.Width)
                ? leading.DesiredSize.Width + Spacing + trailingWidth
                : availableSize.Width;

            return new Size(width, Math.Max(leading.DesiredSize.Height, trailing.DesiredSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Children.Count < 2)
                return finalSize;

            var leading = Children[0];
            var trailing = Children[1];
            var trailingWidth = ResolveTrailingWidth(finalSize.Width, leading.DesiredSize.Width);
            var leadingWidth = ResolveLeadingWidth(finalSize.Width, trailingWidth);

            leading.Arrange(new Rect(0, 0, leadingWidth, finalSize.Height));
            trailing.Arrange(new Rect(finalSize.Width - trailingWidth, 0, trailingWidth, finalSize.Height));

            return finalSize;
        }

        double ResolveTrailingWidth(double availableWidth, double leadingWidth)
        {
            // An unbounded row gives the trailing child its minimum, as there is no space left to share.
            if (double.IsInfinity(availableWidth))
                return TrailingMinWidth;

            var remainingWidth = availableWidth - Spacing - leadingWidth;

            return Math.Clamp(remainingWidth, TrailingMinWidth, TrailingMaxWidth);
        }

        double ResolveLeadingWidth(double availableWidth, double trailingWidth) =>
            Math.Max(0, availableWidth - Spacing - trailingWidth);
    }
}
