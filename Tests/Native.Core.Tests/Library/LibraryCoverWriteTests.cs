using Native.Core.Tests.Scenarios;

namespace Native.Core.Tests.Library;

public sealed class LibraryCoverWriteTests(LibraryCoverWriteFixture fixture) : IClassFixture<LibraryCoverWriteFixture>
{
    [Theory]
    [InlineData("Track cover update reserves and uploads one picture before one track update")]
    [InlineData("Playlist cover creation reserves and uploads one picture before one playlist create")]
    [InlineData("A confirmed playlist create closes and clears its form after detail failures without retrying or inventing a count")]
    [InlineData("A confirmed update opens the returned playlist when its summary detail is omitted")]
    public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
}
