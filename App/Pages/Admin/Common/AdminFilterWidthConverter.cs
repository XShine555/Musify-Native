using System.Globalization;
using Avalonia.Data.Converters;

namespace Musify.Native.Pages.Admin.Common
{
    // WebApp compact administration filters share one row: a third of the bar each, minus the two gaps.
    public sealed class AdminFilterWidthConverter : IValueConverter
    {
        const int Columns = 3;

        const double Gap = 12;

        public static AdminFilterWidthConverter Instance { get; } = new AdminFilterWidthConverter();

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is double width
                ? Math.Max(0, Math.Floor((width - (Columns - 1) * Gap) / Columns))
                : 0d;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
