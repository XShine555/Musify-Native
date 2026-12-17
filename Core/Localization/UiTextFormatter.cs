using System.Globalization;

namespace Musify.Native.Core.Localization
{
    public static class UiTextFormatter
    {
        public static string Format(string format, params object[] arguments) =>
            string.Format(CultureInfo.CurrentCulture, format, arguments);

        public static string Count(int count, string singularFormat, string pluralFormat) =>
            Format(count == 1 ? singularFormat : pluralFormat, count);
    }
}
