using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Features.Home
{
    public sealed class HomeViewModelTests(HomeViewModelFixture fixture) : IClassFixture<HomeViewModelFixture>
    {
        [Theory]
        [InlineData("Home loads mixes without error")]
        [InlineData("Home keeps the ten most recent tracks and first six mixes")]
        [InlineData("Home stats and derived labels reflect loaded history and listening data")]
        [InlineData("Listen now enables when Home has recent tracks or playable mixes")]
        [InlineData("Home presents the library's first-three playlist projection")]
        [InlineData("Listen now chooses recent tracks before any available mix")]
        [InlineData("Listen now falls back to the first playable mix when history is empty")]
        [InlineData("Listen now starts remote playback with the loaded recent-track selection")]
        [InlineData("Viewer reset clears Home history, mixes, playlist cards and listening stats")]
        [InlineData("The latest Home request applies its successful history response")]
        [InlineData("A delayed successful superseded history response cannot replace newer Home data")]
        [InlineData("A successful delayed response cannot repopulate Home after synchronous account invalidation")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
