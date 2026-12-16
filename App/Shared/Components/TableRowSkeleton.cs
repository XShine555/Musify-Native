using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Musify.Native.Shared.Components
{
    // The skeleton of one desktop table row: the row surface of the loaded table, a tile with its name and a short
    // bar in every other data column. Built in code because every table has its own columns.
    public sealed class TableRowSkeleton : Border
    {
        const double TileSize = 48;

        const double CellInset = 16;

        const double TextHeight = 18;

        static readonly double[] _cellWidths = [64, 48, 56, 40];

        // Column widths as in the loaded table, for example "22*,16*,17*".
        public string Columns { get; set; } = "*";

        public int TileColumn { get; set; }

        // Trailing columns that hold actions, which the loaded row only shows on hover.
        public int EmptyColumnCount { get; set; }

        public bool AlignsEnd { get; set; }

        public bool IsRound { get; set; }

        protected override Type StyleKeyOverride => typeof(Border);

        public TableRowSkeleton()
        {
            Classes.Add("admin-row");
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            if (Child == null)
                Child = CreateCells();

            base.OnAttachedToVisualTree(eventArgs);
        }

        Grid CreateCells()
        {
            var cells = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns) };
            var dataColumnCount = cells.ColumnDefinitions.Count - EmptyColumnCount;
            for (var column = 0; column < dataColumnCount; column++)
            {
                var cell = column == TileColumn ? CreateTileCell() : CreateTextCell(column);
                Grid.SetColumn(cell, column);
                cells.Children.Add(cell);
            }

            return cells;
        }

        Control CreateTileCell()
        {
            var tile = new SkeletonBone { Width = TileSize, Height = TileSize };
            tile.Classes.Set("circle", IsRound);
            var name = CreateLine();
            name.Classes.Add("title");
            Grid.SetColumn(name, 1);

            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 12,
                Margin = new Thickness(CellInset, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true,
                Children = { tile, name }
            };
        }

        Control CreateTextCell(int column)
        {
            var text = CreateLine();
            text.Width = _cellWidths[column % _cellWidths.Length];
            text.Margin = new Thickness(CellInset, 0);
            text.Classes.Set("end", AlignsEnd);

            return text;
        }

        static SkeletonBone CreateLine() => new SkeletonBone
        {
            Height = TextHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "line" }
        };
    }
}
