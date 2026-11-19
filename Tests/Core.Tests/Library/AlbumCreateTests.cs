using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class AlbumCreateTests(AlbumCreateFixture fixture) : IClassFixture<AlbumCreateFixture>
    {
        [Theory]
        [InlineData("A definite album create 4xx unblocks the form after one picture upload")]
        [InlineData("An uncertain album create result remains blocked instead of retrying creation")]
        [InlineData("A blocked album form sends no second reservation, upload, or create request")]
        [InlineData("A failed first album track add returns the created album, stops later adds, and preserves refresh failure separately")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
