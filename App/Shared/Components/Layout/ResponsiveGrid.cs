using Avalonia;
using Avalonia.Controls;

namespace Musify.Native.Shared.Components.Layout
{
    public sealed class ResponsiveGrid : Grid
    {
        public static readonly StyledProperty<string> LayoutColumnsProperty =
            AvaloniaProperty.Register<ResponsiveGrid, string>(nameof(LayoutColumns), "*");

        public static readonly StyledProperty<string> LayoutRowsProperty =
            AvaloniaProperty.Register<ResponsiveGrid, string>(nameof(LayoutRows), "*");

        public string LayoutColumns
        {
            get => GetValue(LayoutColumnsProperty);
            set => SetValue(LayoutColumnsProperty, value);
        }

        public string LayoutRows
        {
            get => GetValue(LayoutRowsProperty);
            set => SetValue(LayoutRowsProperty, value);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == LayoutColumnsProperty)
                ColumnDefinitions = new ColumnDefinitions(LayoutColumns);
            else if (change.Property == LayoutRowsProperty)
                RowDefinitions = new RowDefinitions(LayoutRows);
        }
    }
}
