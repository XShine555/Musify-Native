using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Musify.Native.Shared.Components.Skeletons
{
    public sealed class CompactRowSkeleton : Border
    {
        const double TileSize = 32;

        const double ActionSize = 32;

        const double TitleHeight = 20;

        const double MetaHeight = 16;

        const double NumberColumnWidth = 28;

        const double NumberWidth = 12;

        const double ColumnSpacing = 12;

        public int LineCount { get; set; } = 2;

        public bool ShowsNumber { get; set; }

        public bool IsRound { get; set; }

        public double TrailingWidth { get; set; }

        public int ActionCount { get; set; }

        protected override Type StyleKeyOverride => typeof(Border);

        public CompactRowSkeleton()
        {
            Classes.Add("admin-compact-row");
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            if (Child == null)
                Child = CreateContent();

            base.OnAttachedToVisualTree(eventArgs);
        }

        Control CreateContent()
        {
            var cells = CreateCells();
            if (!ShowsNumber)
                return cells;

            var number = new SkeletonBone
            {
                Width = NumberWidth,
                Height = MetaHeight,
                VerticalAlignment = VerticalAlignment.Center,
                Classes = { "line", "center" }
            };
            Grid.SetColumn(cells, 1);

            return new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(NumberColumnWidth, GridUnitType.Pixel),
                    new ColumnDefinition(GridLength.Star)
                ],
                ColumnSpacing = ColumnSpacing,
                Children = { number, cells }
            };
        }

        Grid CreateCells()
        {
            var tile = new SkeletonBone
            {
                Width = TileSize,
                Height = TileSize,
                VerticalAlignment = VerticalAlignment.Center
            };
            tile.Classes.Set("circle", IsRound);

            var lines = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            for (var line = 0; line < LineCount; line++)
                lines.Children.Add(new SkeletonBone
                {
                    Height = line == 0 ? TitleHeight : MetaHeight,
                    Classes = { "line", line == 0 ? "title" : "name" }
                });
            Grid.SetColumn(lines, 1);

            var trailing = CreateTrailing();
            Grid.SetColumn(trailing, 2);

            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("32,*,Auto"),
                ColumnSpacing = ColumnSpacing,
                Children = { tile, lines, trailing }
            };
        }

        StackPanel CreateTrailing()
        {
            var trailing = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (TrailingWidth > 0)
                trailing.Children.Add(new SkeletonBone { Width = TrailingWidth, Height = MetaHeight, Classes = { "line" } });

            for (var action = 0; action < ActionCount; action++)
                trailing.Children.Add(new SkeletonBone { Width = ActionSize, Height = ActionSize, Classes = { "circle" } });

            return trailing;
        }
    }
}
