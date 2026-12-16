using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Shared
{
    public sealed class DurationFormatterTests
    {
        [Theory]
        [InlineData(0, "0:00")]
        [InlineData(5.9, "0:05")]
        [InlineData(65, "1:05")]
        [InlineData(3599.9, "59:59")]
        [InlineData(3600, "1:00:00")]
        [InlineData(3725, "1:02:05")]
        [InlineData(-4, "0:00")]
        [InlineData(double.NaN, "0:00")]
        public void ClockShowsHoursOnlyFromOneHour(double seconds, string expected) =>
            Assert.Equal(expected, DurationFormatter.Clock(seconds));

        [Theory]
        [InlineData(0, "0:00")]
        [InlineData(65, "1:05")]
        [InlineData(3725, "62:05")]
        [InlineData(-1, "0:00")]
        public void TotalMinutesClockKeepsCountingMinutes(double seconds, string expected) =>
            Assert.Equal(expected, DurationFormatter.TotalMinutesClock(seconds));

        [Theory]
        [InlineData(0, "0 min 00 s")]
        [InlineData(65.8, "1 min 05 s")]
        [InlineData(3725, "62 min 05 s")]
        [InlineData(-30, "0 min 00 s")]
        public void MinutesAndSecondsPadsTheSeconds(double seconds, string expected) =>
            Assert.Equal(expected, DurationFormatter.MinutesAndSeconds(seconds));

        [Theory]
        [InlineData(0, "0 min 0 s")]
        [InlineData(65.8, "1 min 5 s")]
        [InlineData(3725, "62 min 5 s")]
        public void MinutesAndSecondsWithoutPaddingKeepsTheSecondsShort(double seconds, string expected) =>
            Assert.Equal(expected, DurationFormatter.MinutesAndSecondsWithoutPadding(seconds));

        [Theory]
        [InlineData(0, "0h 0m")]
        [InlineData(3661, "1h 1m")]
        [InlineData(90000, "25h 0m")]
        public void HoursAndMinutesDropTheSeconds(double seconds, string expected) =>
            Assert.Equal(expected, DurationFormatter.HoursAndMinutes(seconds));
    }
}
