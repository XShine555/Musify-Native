using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // Lays its children out in rows of equal-width columns that fill the available width. The column count is fixed
    // with Columns, or derived from MinItemWidth (as many columns as fit, within MinColumns and MaxColumns). Items
    // never grow wider than MaxItemWidth, so a wide panel leaves the space on the right free instead of stretching.
    public sealed class UniformWrapPanel : Panel
    {
        public static readonly StyledProperty<int> ColumnsProperty =
            AvaloniaProperty.Register<UniformWrapPanel, int>(nameof(Columns));

        public static readonly StyledProperty<int> MinColumnsProperty =
            AvaloniaProperty.Register<UniformWrapPanel, int>(nameof(MinColumns), 1);

        public static readonly StyledProperty<int> MaxColumnsProperty =
            AvaloniaProperty.Register<UniformWrapPanel, int>(nameof(MaxColumns), int.MaxValue);

        public static readonly StyledProperty<double> MinItemWidthProperty =
            AvaloniaProperty.Register<UniformWrapPanel, double>(nameof(MinItemWidth));

        public static readonly StyledProperty<double> MaxItemWidthProperty =
            AvaloniaProperty.Register<UniformWrapPanel, double>(nameof(MaxItemWidth), double.PositiveInfinity);

        public static readonly StyledProperty<double> ColumnSpacingProperty =
            AvaloniaProperty.Register<UniformWrapPanel, double>(nameof(ColumnSpacing));

        public static readonly StyledProperty<double> RowSpacingProperty =
            AvaloniaProperty.Register<UniformWrapPanel, double>(nameof(RowSpacing));

        static UniformWrapPanel()
        {
            AffectsMeasure<UniformWrapPanel>(
                ColumnsProperty,
                MinColumnsProperty,
                MaxColumnsProperty,
                MinItemWidthProperty,
                MaxItemWidthProperty,
                ColumnSpacingProperty,
                RowSpacingProperty);
        }

        // Zero: derive the count from MinItemWidth.
        public int Columns
        {
            get => GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }

        public int MinColumns
        {
            get => GetValue(MinColumnsProperty);
            set => SetValue(MinColumnsProperty, value);
        }

        public int MaxColumns
        {
            get => GetValue(MaxColumnsProperty);
            set => SetValue(MaxColumnsProperty, value);
        }

        public double MinItemWidth
        {
            get => GetValue(MinItemWidthProperty);
            set => SetValue(MinItemWidthProperty, value);
        }

        public double MaxItemWidth
        {
            get => GetValue(MaxItemWidthProperty);
            set => SetValue(MaxItemWidthProperty, value);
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

        protected override Size MeasureOverride(Size availableSize)
        {
            var items = Children.Where(child => child.IsVisible).ToList();
            var layout = ResolveColumns(availableSize.Width);
            var rowHeights = new List<double>();

            for (var index = 0; index < items.Count; index++)
            {
                items[index].Measure(new Size(layout.ItemWidth, double.PositiveInfinity));

                var row = index / layout.Count;
                if (row == rowHeights.Count)
                    rowHeights.Add(0);

                rowHeights[row] = Math.Max(rowHeights[row], items[index].DesiredSize.Height);
            }

            var columnsInUse = Math.Min(layout.Count, items.Count);
            var width = columnsInUse * layout.ItemWidth + Math.Max(0, columnsInUse - 1) * ColumnSpacing;
            var height = rowHeights.Sum() + Math.Max(0, rowHeights.Count - 1) * RowSpacing;

            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var items = Children.Where(child => child.IsVisible).ToList();
            var layout = ResolveColumns(finalSize.Width);
            var top = 0.0;

            for (var rowStart = 0; rowStart < items.Count; rowStart += layout.Count)
            {
                var row = items.Skip(rowStart).Take(layout.Count).ToList();
                var rowHeight = row.Max(item => item.DesiredSize.Height);

                for (var column = 0; column < row.Count; column++)
                {
                    var left = column * (layout.ItemWidth + ColumnSpacing);
                    row[column].Arrange(new Rect(left, top, layout.ItemWidth, rowHeight));
                }

                top += rowHeight + RowSpacing;
            }

            return finalSize;
        }

        ColumnLayout ResolveColumns(double availableWidth)
        {
            // Without a width to share, every item keeps the smallest width it asks for in one column.
            if (double.IsInfinity(availableWidth))
                return new ColumnLayout(Math.Max(1, Columns), Math.Min(MinItemWidth, MaxItemWidth));

            var count = Columns > 0 ? Columns : CountColumnsThatFit(availableWidth);
            var gaps = (count - 1) * ColumnSpacing;
            var itemWidth = Math.Min(Math.Max(0, availableWidth - gaps) / count, MaxItemWidth);

            return new ColumnLayout(count, itemWidth);
        }

        int CountColumnsThatFit(double availableWidth)
        {
            var count = (int)Math.Floor((availableWidth + ColumnSpacing) / (MinItemWidth + ColumnSpacing));

            return Math.Clamp(count, Math.Max(1, MinColumns), Math.Max(1, MaxColumns));
        }

        readonly record struct ColumnLayout(int Count, double ItemWidth);
    }
}
