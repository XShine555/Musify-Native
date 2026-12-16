using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Pages.Home
{
    public sealed class HomeViewModelTests(HomeViewModelFixture fixture) : IClassFixture<HomeViewModelFixture>
    {
        [Theory]
        [InlineData("Home loads mixes without error")]
        [InlineData("Home keeps the ten most recent tracks and first six mixes")]
        [InlineData("Home stats and derived labels reflect loaded history and listening data")]
        [InlineData("Home presents the library's first-three playlist projection")]
        [InlineData("Viewer reset clears Home history, mixes, playlist cards and listening stats")]
        [InlineData("The latest Home request applies its successful history response")]
        [InlineData("A delayed successful superseded history response cannot replace newer Home data")]
        [InlineData("A successful delayed response cannot repopulate Home after synchronous account invalidation")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
