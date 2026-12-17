using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Shared
{
    public static class DurationFormatter
    {
        const int SecondsPerMinute = 60;

        const int SecondsPerHour = 3600;

        static readonly CompositeFormat _minutesPaddedSeconds =
            CompositeFormat.Parse(UiText.DurationMinutesPaddedSecondsFormat);

        static readonly CompositeFormat _minutesSeconds = CompositeFormat.Parse(UiText.DurationMinutesSecondsFormat);

        static readonly CompositeFormat _hoursMinutes = CompositeFormat.Parse(UiText.DurationHoursMinutesFormat);

        public static string Clock(double seconds)
        {
            var total = ToWholeSeconds(seconds);
            var hours = total / SecondsPerHour;
            var minutes = total % SecondsPerHour / SecondsPerMinute;
            var remainder = total % SecondsPerMinute;

            if (hours > 0)
                return FormattableString.Invariant($"{hours}:{minutes:00}:{remainder:00}");

            return FormattableString.Invariant($"{minutes}:{remainder:00}");
        }

        public static string TotalMinutesClock(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return FormattableString.Invariant($"{total / SecondsPerMinute}:{total % SecondsPerMinute:00}");
        }

        public static string MinutesAndSeconds(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return string.Format(
                CultureInfo.InvariantCulture,
                _minutesPaddedSeconds,
                total / SecondsPerMinute,
                total % SecondsPerMinute);
        }

        public static string MinutesAndSecondsWithoutPadding(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return string.Format(
                CultureInfo.InvariantCulture,
                _minutesSeconds,
                total / SecondsPerMinute,
                total % SecondsPerMinute);
        }

        public static string HoursAndMinutes(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return string.Format(
                CultureInfo.InvariantCulture,
                _hoursMinutes,
                total / SecondsPerHour,
                total % SecondsPerHour / SecondsPerMinute);
        }

        static long ToWholeSeconds(double seconds) => double.IsFinite(seconds) ? (long)Math.Max(0, seconds) : 0;
    }
}
