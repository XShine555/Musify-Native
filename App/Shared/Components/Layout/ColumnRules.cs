namespace Musify.Native.Shared.Components.Layout
{
    public readonly record struct ColumnRules(
        int Columns,
        int MinColumns,
        int MaxColumns,
        double MinItemWidth,
        double MaxItemWidth,
        double ColumnSpacing)
    {
        public ColumnLayout Resolve(double availableWidth)
        {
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
    }
}
