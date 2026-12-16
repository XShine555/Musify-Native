using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace Musify.Native.Shared.Converters
{
    // Mirrors CSS clamp(min, width * scale, max): no style can express a clamped proportion of a width.
    public sealed class ClampedProportionConverter : IValueConverter
    {
        public double Scale { get; set; }

        public double Minimum { get; set; }

        public double Maximum { get; set; }

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not double width)
                return AvaloniaProperty.UnsetValue;

            return Math.Clamp(width * Scale, Minimum, Maximum);
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
