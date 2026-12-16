using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Tests.Localization
{
    public sealed class UiTextFormatterTests
    {
        [Fact]
        public void FormatFillsTheArgumentsInOrder() =>
            Assert.Equal(
                "Added \"Night\" to \"Late\".",
                UiTextFormatter.Format(UiText.AlbumAddedToPlaylistFormat, "Night", "Late"));

        [Theory]
        [InlineData(0, "0 songs")]
        [InlineData(1, "1 song")]
        [InlineData(2, "2 songs")]
        public void CountPicksTheSingularFormatOnlyForOne(int count, string expected) =>
            Assert.Equal(
                expected,
                UiTextFormatter.Count(count, UiText.SongCountSingularFormat, UiText.SongCountFormat));
    }
}
