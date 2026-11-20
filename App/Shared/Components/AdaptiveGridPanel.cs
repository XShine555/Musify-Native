using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components
{
    // No XAML property can express the largest column count that keeps every item at least MinItemWidth wide.
    public sealed class AdaptiveGridPanel : Panel
    {
        public static readonly StyledProperty<double> MinItemWidthProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, double>(nameof(MinItemWidth), 1);

        public static readonly StyledProperty<double> SpacingProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, double>(nameof(Spacing));

        static AdaptiveGridPanel()
        {
            AffectsMeasure<AdaptiveGridPanel>(MinItemWidthProperty, SpacingProperty);
        }

        public double MinItemWidth
        {
            get => GetValue(MinItemWidthProperty);
            set => SetValue(MinItemWidthProperty, value);
        }

        public double Spacing
        {
            get => GetValue(SpacingProperty);
            set => SetValue(SpacingProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var columnCount = GetColumnCount(availableSize.Width);
            var itemWidth = GetItemWidth(availableSize.Width, columnCount);
            var visibleIndex = 0;
            var rowHeight = 0d;
            var totalHeight = 0d;

            foreach (var child in Children)
            {
                if (!child.IsVisible)
                    continue;

                child.Measure(new Size(itemWidth, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
                visibleIndex++;

                if (visibleIndex % columnCount == 0)
                {
                    totalHeight += rowHeight + Spacing;
                    rowHeight = 0;
                }
            }

            if (visibleIndex % columnCount != 0)
                totalHeight += rowHeight + Spacing;

            var width = double.IsInfinity(availableSize.Width) ? itemWidth : availableSize.Width;
            return new Size(width, Math.Max(0, totalHeight - Spacing));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var columnCount = GetColumnCount(finalSize.Width);
            var itemWidth = GetItemWidth(finalSize.Width, columnCount);
            var visibleIndex = 0;
            var rowTop = 0d;
            var rowHeight = 0d;
            var rowChildren = new List<Control>();

            foreach (var child in Children)
            {
                if (!child.IsVisible)
                    continue;

                rowChildren.Add(child);
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
                visibleIndex++;

                if (visibleIndex % columnCount == 0)
                {
                    ArrangeRow(rowChildren, rowTop, itemWidth, rowHeight);
                    rowTop += rowHeight + Spacing;
                    rowHeight = 0;
                    rowChildren.Clear();
                }
            }

            ArrangeRow(rowChildren, rowTop, itemWidth, rowHeight);
            return finalSize;
        }

        void ArrangeRow(List<Control> rowChildren, double top, double itemWidth, double rowHeight)
        {
            for (var column = 0; column < rowChildren.Count; column++)
                rowChildren[column].Arrange(new Rect(column * (itemWidth + Spacing), top, itemWidth, rowHeight));
        }

        int GetColumnCount(double availableWidth)
        {
            if (double.IsInfinity(availableWidth))
                return 1;

            return Math.Max(1, (int)Math.Floor((availableWidth + Spacing) / (MinItemWidth + Spacing)));
        }

        double GetItemWidth(double availableWidth, int columnCount)
        {
            if (double.IsInfinity(availableWidth))
                return MinItemWidth;

            return (availableWidth - ((columnCount - 1) * Spacing)) / columnCount;
        }
    }
}
