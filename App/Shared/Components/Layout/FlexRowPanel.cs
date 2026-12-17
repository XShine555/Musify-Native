using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    // A single CSS flex row with justify-content: space-between. Each child starts at its Basis (its desired width when
    // Basis is NaN), then grows by its Grow share while there is free space, or shrinks in proportion to Shrink times
    // its basis when the row is too narrow, never below its MinWidth. Space left over after growing goes between the
    // children, never less than Gap.
    public sealed class FlexRowPanel : Panel
    {
        public static readonly StyledProperty<double> GapProperty =
            AvaloniaProperty.Register<FlexRowPanel, double>(nameof(Gap));

        public static readonly AttachedProperty<double> BasisProperty =
            AvaloniaProperty.RegisterAttached<FlexRowPanel, Control, double>("Basis", double.NaN);

        public static readonly AttachedProperty<double> GrowProperty =
            AvaloniaProperty.RegisterAttached<FlexRowPanel, Control, double>("Grow");

        public static readonly AttachedProperty<double> ShrinkProperty =
            AvaloniaProperty.RegisterAttached<FlexRowPanel, Control, double>("Shrink", 1);

        static FlexRowPanel()
        {
            AffectsMeasure<FlexRowPanel>(GapProperty);
            AffectsParentMeasure<FlexRowPanel>(BasisProperty, GrowProperty, ShrinkProperty);
        }

        public double Gap
        {
            get => GetValue(GapProperty);
            set => SetValue(GapProperty, value);
        }

        public static double GetBasis(Control control) => control.GetValue(BasisProperty);

        public static void SetBasis(Control control, double value) => control.SetValue(BasisProperty, value);

        public static double GetGrow(Control control) => control.GetValue(GrowProperty);

        public static void SetGrow(Control control, double value) => control.SetValue(GrowProperty, value);

        public static double GetShrink(Control control) => control.GetValue(ShrinkProperty);

        public static void SetShrink(Control control, double value) => control.SetValue(ShrinkProperty, value);

        protected override Size MeasureOverride(Size availableSize)
        {
            var items = VisibleChildren();
            if (items.Count == 0)
                return default;

            var widths = ResolveWidths(items, availableSize.Width);
            var height = 0.0;

            for (var index = 0; index < items.Count; index++)
            {
                items[index].Measure(new Size(widths[index], availableSize.Height));
                height = Math.Max(height, items[index].DesiredSize.Height);
            }

            var width = double.IsInfinity(availableSize.Width) ? widths.Sum() + TotalGap(items.Count) : availableSize.Width;
            return new Size(width, height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var items = VisibleChildren();
            if (items.Count == 0)
                return finalSize;

            var widths = ResolveWidths(items, finalSize.Width);
            var leftover = Math.Max(0, finalSize.Width - widths.Sum() - TotalGap(items.Count));
            var gap = items.Count > 1 ? Gap + leftover / (items.Count - 1) : 0;
            var x = 0.0;

            for (var index = 0; index < items.Count; index++)
            {
                items[index].Arrange(new Rect(x, 0, widths[index], finalSize.Height));
                x += widths[index] + gap;
            }

            return finalSize;
        }

        List<Control> VisibleChildren()
        {
            var items = new List<Control>();
            foreach (var child in Children)
            {
                if (child.IsVisible)
                    items.Add(child);
            }

            return items;
        }

        double TotalGap(int count) => Gap * Math.Max(0, count - 1);

        double[] ResolveWidths(List<Control> items, double availableWidth)
        {
            var bases = new double[items.Count];
            for (var index = 0; index < items.Count; index++)
                bases[index] = Clamp(items[index], HypotheticalWidth(items[index]));

            if (double.IsInfinity(availableWidth))
                return bases;

            var widths = (double[])bases.Clone();
            var frozen = new bool[items.Count];

            // Resolve flexible lengths the way CSS does: distribute the free space from the bases, freeze the items a
            // limit stopped, and distribute again among the rest until no limit is hit.
            while (true)
            {
                var used = 0.0;
                for (var index = 0; index < items.Count; index++)
                    used += frozen[index] ? widths[index] : bases[index];

                var free = availableWidth - TotalGap(items.Count) - used;
                var growing = free > 0;
                var totalFactor = 0.0;

                for (var index = 0; index < items.Count; index++)
                {
                    if (!frozen[index])
                        totalFactor += Factor(items[index], bases[index], growing);
                }

                var anyClamped = false;
                for (var index = 0; index < items.Count; index++)
                {
                    if (frozen[index])
                        continue;

                    var share = totalFactor > 0 ? free * Factor(items[index], bases[index], growing) / totalFactor : 0;
                    var target = bases[index] + share;
                    widths[index] = Clamp(items[index], target);

                    if (widths[index] != target)
                    {
                        frozen[index] = true;
                        anyClamped = true;
                    }
                }

                if (!anyClamped)
                    return widths;
            }
        }

        static double HypotheticalWidth(Control item)
        {
            var basis = GetBasis(item);
            if (!double.IsNaN(basis))
                return basis;

            item.Measure(Size.Infinity);
            return item.DesiredSize.Width;
        }

        static double Factor(Control item, double basis, bool growing) =>
            growing ? GetGrow(item) : GetShrink(item) * basis;

        static double Clamp(Control item, double width) => Math.Clamp(width, item.MinWidth, item.MaxWidth);
    }
}
