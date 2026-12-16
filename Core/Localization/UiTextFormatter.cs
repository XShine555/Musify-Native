using System.Globalization;

namespace Musify.Native.Core.Localization
{
    // Formats the UiText format constants for the current culture.
    public static class UiTextFormatter
    {
        public static string Format(string format, params object[] arguments) =>
            string.Format(CultureInfo.CurrentCulture, format, arguments);

        // Picks the singular or the plural format for the count. Both formats take the count as {0}.
        public static string Count(int count, string singularFormat, string pluralFormat) =>
            Format(count == 1 ? singularFormat : pluralFormat, count);
    }
}
