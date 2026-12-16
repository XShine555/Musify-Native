using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Shared
{
    // Every method truncates to whole seconds and shows a negative or non-finite duration as zero.
    public static class DurationFormatter
    {
        const int SecondsPerMinute = 60;

        const int SecondsPerHour = 3600;

        static readonly CompositeFormat _minutesPaddedSeconds =
            CompositeFormat.Parse(UiText.DurationMinutesPaddedSecondsFormat);

        static readonly CompositeFormat _minutesSeconds = CompositeFormat.Parse(UiText.DurationMinutesSecondsFormat);

        static readonly CompositeFormat _hoursMinutes = CompositeFormat.Parse(UiText.DurationHoursMinutesFormat);

        // Player clock: 3:05, or 1:02:03 from one hour on.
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

        // Counts all minutes, so an hour and two minutes reads 62:03 instead of switching to hours.
        public static string TotalMinutesClock(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return FormattableString.Invariant($"{total / SecondsPerMinute}:{total % SecondsPerMinute:00}");
        }

        // Collection header: 12 min 05 s.
        public static string MinutesAndSeconds(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return string.Format(
                CultureInfo.InvariantCulture,
                _minutesPaddedSeconds,
                total / SecondsPerMinute,
                total % SecondsPerMinute);
        }

        // Compact header of the web favorites page: 12 min 5 s.
        public static string MinutesAndSecondsWithoutPadding(double seconds)
        {
            var total = ToWholeSeconds(seconds);

            return string.Format(
                CultureInfo.InvariantCulture,
                _minutesSeconds,
                total / SecondsPerMinute,
                total % SecondsPerMinute);
        }

        // Listening statistics: 5h 20m.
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
