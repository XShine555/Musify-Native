using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class LibraryCoverWriteTests(LibraryCoverWriteFixture fixture) : IClassFixture<LibraryCoverWriteFixture>
    {
        [Theory]
        [InlineData("Track cover update reserves and uploads one picture, then sends one track update and one image PATCH")]
        [InlineData("Clearing a playlist description sends a null description with the full metadata")]
        [InlineData("A playlist cover change sends the full PUT and then one image PATCH with the intent")]
        [InlineData("Playlist cover creation reserves and uploads one picture before one playlist create")]
        [InlineData("A confirmed playlist create closes and clears its form after detail failures without retrying or inventing a count")]
        [InlineData("A confirmed update opens the returned playlist when its summary detail is omitted")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
