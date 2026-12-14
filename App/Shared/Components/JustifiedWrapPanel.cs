using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    // Wraps items at their natural width and shares each full line's spare width equally among its items, so every
    // line but the last ends at the right edge. The last line keeps natural widths, left aligned. WrapPanel cannot
    // grow its items.
    public sealed class JustifiedWrapPanel : Panel
    {
        public static readonly StyledProperty<double> ItemSpacingProperty =
            AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(ItemSpacing));

        public static readonly StyledProperty<double> LineSpacingProperty =
            AvaloniaProperty.Register<JustifiedWrapPanel, double>(nameof(LineSpacing));

        static JustifiedWrapPanel()
        {
            AffectsMeasure<JustifiedWrapPanel>(ItemSpacingProperty, LineSpacingProperty);
        }

        public double ItemSpacing
        {
            get => GetValue(ItemSpacingProperty);
            set => SetValue(ItemSpacingProperty, value);
        }

        public double LineSpacing
        {
            get => GetValue(LineSpacingProperty);
            set => SetValue(LineSpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var child in Children)
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));

            var lines = GetLines(availableSize.Width);
            var height = lines.Sum(line => line.Height) + (Math.Max(0, lines.Count - 1) * LineSpacing);
            var width = double.IsInfinity(availableSize.Width)
                ? lines.Select(line => line.NaturalWidth).DefaultIfEmpty(0).Max()
                : availableSize.Width;

            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var lines = GetLines(finalSize.Width);
            var top = 0d;

            for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                var line = lines[lineIndex];
                var isLastLine = lineIndex == lines.Count - 1;
                var extraPerItem = isLastLine ? 0 : Math.Max(0, finalSize.Width - line.NaturalWidth) / line.Items.Count;
                var left = 0d;

                foreach (var child in line.Items)
                {
                    var width = child.DesiredSize.Width + extraPerItem;
                    child.Arrange(new Rect(left, top, width, line.Height));
                    left += width + ItemSpacing;
                }

                top += line.Height + LineSpacing;
            }

            return finalSize;
        }

        List<WrapLine> GetLines(double availableWidth)
        {
            var lines = new List<WrapLine>();
            var current = new WrapLine();

            foreach (var child in Children)
            {
                if (!child.IsVisible)
                    continue;

                var childWidth = child.DesiredSize.Width;
                var widthWithChild = current.Items.Count == 0
                    ? childWidth
                    : current.NaturalWidth + ItemSpacing + childWidth;

                if (current.Items.Count > 0 && widthWithChild > availableWidth)
                {
                    lines.Add(current);
                    current = new WrapLine();
                    widthWithChild = childWidth;
                }

                current.Items.Add(child);
                current.NaturalWidth = widthWithChild;
                current.Height = Math.Max(current.Height, child.DesiredSize.Height);
            }

            if (current.Items.Count > 0)
                lines.Add(current);

            return lines;
        }

        sealed class WrapLine
        {
            public List<Control> Items { get; } = new List<Control>();

            public double NaturalWidth { get; set; }

            public double Height { get; set; }
        }
    }
}
