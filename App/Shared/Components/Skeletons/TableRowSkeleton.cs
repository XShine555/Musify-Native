using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Skeletons
{
    public sealed class TableRowSkeleton : Border
    {
        public static readonly StyledProperty<string> ColumnsProperty =
            AvaloniaProperty.Register<TableRowSkeleton, string>(nameof(Columns), "*");

        public static readonly StyledProperty<int> TileColumnProperty =
            AvaloniaProperty.Register<TableRowSkeleton, int>(nameof(TileColumn));

        public static readonly StyledProperty<int> EmptyColumnCountProperty =
            AvaloniaProperty.Register<TableRowSkeleton, int>(nameof(EmptyColumnCount));

        public static readonly StyledProperty<bool> AlignsEndProperty =
            AvaloniaProperty.Register<TableRowSkeleton, bool>(nameof(AlignsEnd));

        public static readonly StyledProperty<bool> IsRoundProperty =
            AvaloniaProperty.Register<TableRowSkeleton, bool>(nameof(IsRound));

        public TableRowSkeleton()
        {
            Classes.Add("admin-row");
            Child = CreateCells();
        }

        public string Columns
        {
            get => GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }

        public int TileColumn
        {
            get => GetValue(TileColumnProperty);
            set => SetValue(TileColumnProperty, value);
        }

        public int EmptyColumnCount
        {
            get => GetValue(EmptyColumnCountProperty);
            set => SetValue(EmptyColumnCountProperty, value);
        }

        public bool AlignsEnd
        {
            get => GetValue(AlignsEndProperty);
            set => SetValue(AlignsEndProperty, value);
        }

        public bool IsRound
        {
            get => GetValue(IsRoundProperty);
            set => SetValue(IsRoundProperty, value);
        }

        protected override Type StyleKeyOverride => typeof(Border);

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == ColumnsProperty
                || change.Property == TileColumnProperty
                || change.Property == EmptyColumnCountProperty
                || change.Property == AlignsEndProperty
                || change.Property == IsRoundProperty)
                Child = CreateCells();
        }

        Grid CreateCells()
        {
            var cells = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns), Classes = { "table-skeleton-cells" } };
            var dataColumnCount = cells.ColumnDefinitions.Count - EmptyColumnCount;
            for (var column = 0; column < dataColumnCount; column++)
            {
                var cell = column == TileColumn ? CreateTileCell() : CreateTextCell();
                Grid.SetColumn(cell, column);
                cells.Children.Add(cell);
            }

            return cells;
        }

        Control CreateTileCell()
        {
            var tile = new SkeletonBone { Classes = { "table-skeleton-tile" } };
            tile.Classes.Set("circle", IsRound);

            var name = new SkeletonBone { Classes = { "line", "title", "table-skeleton-text" } };
            Grid.SetColumn(name, 1);

            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                Classes = { "table-skeleton-tile-cell" },
                Children = { tile, name }
            };
        }

        Control CreateTextCell()
        {
            var text = new SkeletonBone { Classes = { "line", "table-skeleton-text", "table-skeleton-cell" } };
            text.Classes.Set("end", AlignsEnd);

            return text;
        }
    }
}
