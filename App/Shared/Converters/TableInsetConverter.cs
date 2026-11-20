using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace Musify.Native.Shared.Converters
{
    // No style can express a clamped proportion, so the inset is computed here.
    public sealed class TableInsetConverter : IMultiValueConverter
    {
        public double Scale { get; set; }

        public double MinInsetPx { get; set; }

        public double MaxInsetPx { get; set; }

        public double VerticalPx { get; set; }

        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count != 2 || values[0] is not double surfaceWidth || values[1] is not Thickness padding)
                return AvaloniaProperty.UnsetValue;

            var tableWidth = Math.Max(0, surfaceWidth - padding.Left - padding.Right);
            var inset = Math.Clamp(tableWidth * Scale, MinInsetPx, MaxInsetPx);
            return new Thickness(inset, VerticalPx, 0, VerticalPx);
        }
    }
}
