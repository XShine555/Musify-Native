using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class LibraryStoreTests(LibraryStoreFixture fixture) : IClassFixture<LibraryStoreFixture>
    {
        [Theory]
        [InlineData("An unconfigured anonymous library publishes an empty snapshot without an API client")]
        [InlineData("Unconfigured track write is rejected before any request")]
        [InlineData("Complete library refresh has no section error")]
        [InlineData("Owned tracks exclude coauthored tracks with another owner")]
        [InlineData("Favorite refresh preserves the API order")]
        [InlineData("Playlist summaries keep the API total count")]
        [InlineData("Album records remain raw domain models")]
        [InlineData("Snapshot lists are immutable defensive copies")]
        [InlineData("A failed album endpoint reports partial failure and preserves the same-account album section")]
        [InlineData("A failed playlist endpoint preserves the same-account playlist section")]
        [InlineData("A playlist whose detail request fails is omitted while other refreshed summaries remain")]
        [InlineData("ToggleLike uses the server's false result and removes the favorite")]
        [InlineData("ToggleLike returns the server's true result")]
        [InlineData("A newly liked track appends after the remaining favorite order")]
        [InlineData("A same-account authentication event retains records and retags the snapshot generation")]
        [InlineData("Concurrent like request returns its authoritative result")]
        [InlineData("An older favorites response merges a successful like while retaining its other rows")]
        [InlineData("A concurrent like does not discard unrelated full-refresh sections")]
        [InlineData("A delayed old-account response cannot repopulate the new account snapshot")]
        [InlineData("The replacement account snapshot remains current")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
