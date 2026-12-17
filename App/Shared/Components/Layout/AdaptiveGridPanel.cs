using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // Mirrors a CSS grid of repeat(auto-fill, minmax(MinItemWidth, 1fr)): the largest column count that keeps every
    // item at least MinItemWidth wide, with the columns sharing the leftover width. No XAML panel can express it.
    public sealed class AdaptiveGridPanel : Panel
    {
        public static readonly StyledProperty<double> MinItemWidthProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, double>(nameof(MinItemWidth), 1);

        public static readonly StyledProperty<double> ColumnSpacingProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, double>(nameof(ColumnSpacing));

        public static readonly StyledProperty<double> RowSpacingProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, double>(nameof(RowSpacing));

        public static readonly StyledProperty<int> MaxColumnCountProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, int>(nameof(MaxColumnCount), int.MaxValue);

        // CSS auto-fit instead of auto-fill: columns without an item collapse, so a short list stretches to the full
        // width instead of leaving the end of the row empty.
        public static readonly StyledProperty<bool> CollapsesEmptyColumnsProperty =
            AvaloniaProperty.Register<AdaptiveGridPanel, bool>(nameof(CollapsesEmptyColumns));

        static AdaptiveGridPanel()
        {
            AffectsMeasure<AdaptiveGridPanel>(
                MinItemWidthProperty,
                ColumnSpacingProperty,
                RowSpacingProperty,
                MaxColumnCountProperty,
                CollapsesEmptyColumnsProperty);
        }

        public double MinItemWidth
        {
            get => GetValue(MinItemWidthProperty);
            set => SetValue(MinItemWidthProperty, value);
        }

        public double ColumnSpacing
        {
            get => GetValue(ColumnSpacingProperty);
            set => SetValue(ColumnSpacingProperty, value);
        }

        public double RowSpacing
        {
            get => GetValue(RowSpacingProperty);
            set => SetValue(RowSpacingProperty, value);
        }

        public int MaxColumnCount
        {
            get => GetValue(MaxColumnCountProperty);
            set => SetValue(MaxColumnCountProperty, value);
        }

        public bool CollapsesEmptyColumns
        {
            get => GetValue(CollapsesEmptyColumnsProperty);
            set => SetValue(CollapsesEmptyColumnsProperty, value);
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
                    totalHeight += rowHeight + RowSpacing;
                    rowHeight = 0;
                }
            }

            if (visibleIndex % columnCount != 0)
                totalHeight += rowHeight + RowSpacing;

            var width = double.IsInfinity(availableSize.Width) ? itemWidth : availableSize.Width;
            return new Size(width, Math.Max(0, totalHeight - RowSpacing));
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
                    rowTop += rowHeight + RowSpacing;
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
            {
                var left = column * (itemWidth + ColumnSpacing);
                rowChildren[column].Arrange(new Rect(left, top, itemWidth, rowHeight));
            }
        }

        int GetColumnCount(double availableWidth)
        {
            if (double.IsInfinity(availableWidth))
                return 1;

            var fittingColumnCount = (int)Math.Floor((availableWidth + ColumnSpacing) / (MinItemWidth + ColumnSpacing));
            var columnCount = Math.Clamp(fittingColumnCount, 1, Math.Max(1, MaxColumnCount));

            if (!CollapsesEmptyColumns)
                return columnCount;

            var visibleCount = Children.Count(child => child.IsVisible);
            return Math.Clamp(visibleCount, 1, columnCount);
        }

        double GetItemWidth(double availableWidth, int columnCount)
        {
            if (double.IsInfinity(availableWidth))
                return MinItemWidth;

            return Math.Max(0, (availableWidth - ((columnCount - 1) * ColumnSpacing)) / columnCount);
        }
    }
}
