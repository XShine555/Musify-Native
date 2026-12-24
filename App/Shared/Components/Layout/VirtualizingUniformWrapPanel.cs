using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace Musify.Native.Shared.Components.Layout
{
    public sealed class VirtualizingUniformWrapPanel : VirtualizingPanel
    {
        const double CacheViewports = 0.5;

        const int MaximumMeasurePasses = 3;

        const double HeightTolerance = 0.5;

        public static readonly StyledProperty<int> ColumnsProperty =
            UniformWrapPanel.ColumnsProperty.AddOwner<VirtualizingUniformWrapPanel>();

        public static readonly StyledProperty<double> MinItemWidthProperty =
            UniformWrapPanel.MinItemWidthProperty.AddOwner<VirtualizingUniformWrapPanel>();

        public static readonly StyledProperty<double> MaxItemWidthProperty =
            UniformWrapPanel.MaxItemWidthProperty.AddOwner<VirtualizingUniformWrapPanel>();

        public static readonly StyledProperty<double> ColumnSpacingProperty =
            UniformWrapPanel.ColumnSpacingProperty.AddOwner<VirtualizingUniformWrapPanel>();

        public static readonly StyledProperty<double> RowSpacingProperty =
            UniformWrapPanel.RowSpacingProperty.AddOwner<VirtualizingUniformWrapPanel>();

        static readonly AttachedProperty<object?> _recycleKeyProperty =
            AvaloniaProperty.RegisterAttached<VirtualizingUniformWrapPanel, Control, object?>("RecycleKey");

        readonly SortedDictionary<int, Control> _realized = [];

        readonly Dictionary<object, Stack<Control>> _recycled = [];

        ColumnLayout _layout = new ColumnLayout(1, 0);

        IndexRange _range;

        Rect _viewport;

        double _rowHeight;

        static VirtualizingUniformWrapPanel()
        {
            AffectsMeasure<VirtualizingUniformWrapPanel>(
                ColumnsProperty,
                MinItemWidthProperty,
                MaxItemWidthProperty,
                ColumnSpacingProperty,
                RowSpacingProperty);
        }

        public VirtualizingUniformWrapPanel()
        {
            EffectiveViewportChanged += OnEffectiveViewportChanged;
        }

        public int Columns
        {
            get => GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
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

        int RowCount => (Items.Count + _layout.Count - 1) / _layout.Count;

        protected override Size MeasureOverride(Size availableSize)
        {
            _layout = new ColumnRules(Columns, 1, int.MaxValue, MinItemWidth, MaxItemWidth, ColumnSpacing)
                .Resolve(availableSize.Width);

            if (Items.Count == 0)
            {
                RecycleAll();
                return default;
            }

            for (var pass = 0; pass < MaximumMeasurePasses; pass++)
            {
                _range = FindVisibleRange();
                RealizeRange(_range);
                if (!UpdateRowHeight())
                    break;
            }

            var columnsInUse = Math.Min(_layout.Count, Items.Count);
            var width = columnsInUse * _layout.ItemWidth + (columnsInUse - 1) * ColumnSpacing;

            return new Size(width, RowCount * _rowHeight + (RowCount - 1) * RowSpacing);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (var (index, container) in _realized)
                container.Arrange(BoundsOf(index));

            return finalSize;
        }

        protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs eventArgs)
        {
            var isAppended = eventArgs.Action == NotifyCollectionChangedAction.Add
                && eventArgs.NewStartingIndex + (eventArgs.NewItems?.Count ?? 0) == items.Count;
            if (!isAppended)
                RecycleAll();

            InvalidateMeasure();
        }

        protected override Control? ContainerFromIndex(int index) => _realized.GetValueOrDefault(index);

        protected override int IndexFromContainer(Control container)
        {
            foreach (var (index, realized) in _realized)
            {
                if (ReferenceEquals(realized, container))
                    return index;
            }

            return -1;
        }

        protected override IEnumerable<Control> GetRealizedContainers() => _realized.Values;

        protected override Control? ScrollIntoView(int index)
        {
            if (index < 0 || index >= Items.Count)
                return null;

            var container = Realize(index);
            container.Measure(new Size(_layout.ItemWidth, double.PositiveInfinity));
            container.Arrange(BoundsOf(index));
            container.BringIntoView();

            return container;
        }

        protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
        {
            var current = from is Control control ? IndexFromContainer(control) : -1;
            var target = direction switch
            {
                NavigationDirection.First => 0,
                NavigationDirection.Last => Items.Count - 1,
                NavigationDirection.Next => current + 1,
                NavigationDirection.Previous => current - 1,
                NavigationDirection.Right => current + 1,
                NavigationDirection.Left => current - 1,
                NavigationDirection.Down => current + _layout.Count,
                NavigationDirection.Up => current - _layout.Count,
                _ => -1
            };

            if (wrap && Items.Count > 0)
                target = (target + Items.Count) % Items.Count;

            return ScrollIntoView(target);
        }

        void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs eventArgs)
        {
            _viewport = eventArgs.EffectiveViewport;
            if (Items.Count > 0 && FindVisibleRange() != _range)
                InvalidateMeasure();
        }

        IndexRange FindVisibleRange()
        {
            if (_rowHeight <= 0 || _viewport.Height <= 0)
                return new IndexRange(0, Math.Min(_layout.Count, Items.Count) - 1);

            var rowStep = _rowHeight + RowSpacing;
            var cache = _viewport.Height * CacheViewports;
            var firstRow = Math.Clamp((int)Math.Floor((_viewport.Top - cache) / rowStep), 0, RowCount - 1);
            var lastRow = Math.Clamp((int)Math.Floor((_viewport.Bottom + cache) / rowStep), firstRow, RowCount - 1);

            return new IndexRange(
                firstRow * _layout.Count,
                Math.Min((lastRow + 1) * _layout.Count, Items.Count) - 1);
        }

        void RealizeRange(IndexRange range)
        {
            foreach (var index in _realized.Keys.Where(index => !range.Contains(index)).ToArray())
            {
                if (index >= Items.Count || !_realized[index].IsKeyboardFocusWithin)
                    Recycle(index);
            }

            for (var index = range.First; index <= range.Last; index++)
                Realize(index);

            foreach (var container in _realized.Values)
                container.Measure(new Size(_layout.ItemWidth, double.PositiveInfinity));
        }

        bool UpdateRowHeight()
        {
            var height = _realized.Values.Max(container => container.DesiredSize.Height);
            if (Math.Abs(height - _rowHeight) < HeightTolerance)
                return false;

            _rowHeight = height;

            return true;
        }

        Rect BoundsOf(int index) => new Rect(
            index % _layout.Count * (_layout.ItemWidth + ColumnSpacing),
            index / _layout.Count * (_rowHeight + RowSpacing),
            _layout.ItemWidth,
            _rowHeight);

        Control Realize(int index)
        {
            if (_realized.TryGetValue(index, out var realized))
                return realized;

            var generator = ItemContainerGenerator
                ?? throw new InvalidOperationException("The panel needs an items control.");
            var item = Items[index];
            if (!generator.NeedsContainer(item, index, out var recycleKey))
                throw new NotSupportedException("The panel only shows items that need a container.");

            var container = TakeRecycled(recycleKey);
            var isNew = container == null;
            container ??= generator.CreateContainer(item, index, recycleKey);
            container.SetValue(_recycleKeyProperty, recycleKey);
            container.IsVisible = true;

            generator.PrepareItemContainer(container, item, index);
            if (isNew)
                AddInternalChild(container);

            generator.ItemContainerPrepared(container, item, index);
            _realized[index] = container;

            return container;
        }

        void Recycle(int index)
        {
            var container = _realized[index];
            _realized.Remove(index);
            ItemContainerGenerator?.ClearItemContainer(container);

            var recycleKey = container.GetValue(_recycleKeyProperty);
            if (recycleKey == null)
            {
                RemoveInternalChild(container);
                return;
            }

            container.IsVisible = false;
            if (!_recycled.TryGetValue(recycleKey, out var pool))
                _recycled[recycleKey] = pool = new Stack<Control>();

            pool.Push(container);
        }

        void RecycleAll()
        {
            foreach (var index in _realized.Keys.ToArray())
                Recycle(index);

            _range = default;
        }

        Control? TakeRecycled(object? recycleKey) =>
            recycleKey != null && _recycled.TryGetValue(recycleKey, out var pool) && pool.Count > 0 ? pool.Pop() : null;

        readonly record struct IndexRange(int First, int Last)
        {
            public bool Contains(int index) => index >= First && index <= Last;
        }
    }
}
