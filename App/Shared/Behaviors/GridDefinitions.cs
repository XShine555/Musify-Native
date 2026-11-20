using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Behaviors
{
    // A style cannot set Grid.ColumnDefinitions directly: every grid it matches would share one definition list.
    public sealed class GridDefinitions
    {
        public static readonly AttachedProperty<string?> ColumnsProperty =
            AvaloniaProperty.RegisterAttached<GridDefinitions, Grid, string?>("Columns");

        public static readonly AttachedProperty<string?> RowsProperty =
            AvaloniaProperty.RegisterAttached<GridDefinitions, Grid, string?>("Rows");

        static GridDefinitions()
        {
            ColumnsProperty.Changed.AddClassHandler<Grid>(OnColumnsChanged);
            RowsProperty.Changed.AddClassHandler<Grid>(OnRowsChanged);
        }

        public static string? GetColumns(Grid grid) => grid.GetValue(ColumnsProperty);

        public static void SetColumns(Grid grid, string? value) => grid.SetValue(ColumnsProperty, value);

        public static string? GetRows(Grid grid) => grid.GetValue(RowsProperty);

        public static void SetRows(Grid grid, string? value) => grid.SetValue(RowsProperty, value);

        static void OnColumnsChanged(Grid grid, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.NewValue is string definitions && definitions.Length > 0)
                grid.ColumnDefinitions = ColumnDefinitions.Parse(definitions);
        }

        static void OnRowsChanged(Grid grid, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.NewValue is string definitions && definitions.Length > 0)
                grid.RowDefinitions = RowDefinitions.Parse(definitions);
        }
    }
}
