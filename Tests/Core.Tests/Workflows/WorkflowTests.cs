using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Workflows
{
    public sealed class WorkflowTests(WorkflowFixture fixture) : IClassFixture<WorkflowFixture>
    {
        [Theory]
        [InlineData("Signed-in initialization completes")]
        [InlineData("Playlist summaries use the API's authoritative song count")]
        [InlineData("Home playlist cards reuse their loaded playlist song count")]
        [InlineData("Management excludes coauthored tracks owned by another user")]
        [InlineData("Cancelling album creation returns to the albums page")]
        [InlineData("Cancelling playlist creation still returns to the library")]
        [InlineData("Track processing labels preserve every API status enum")]
        [InlineData("One failed library endpoint does not block other signed-in collections")]
        [InlineData("A successful library retry clears partial-load failures")]
        [InlineData("Like-only library snapshots preserve owned-track row identity and album selection without collection resets")]
        [InlineData("Favorite state stays consistent across independent rows")]
        [InlineData("Favorite result uses backend state")]
        [InlineData("A rejected search surfaces its failure")]
        [InlineData("A successful retry clears the previous search failure")]
        [InlineData("Sign-out cancels a pending upload before it can create a track")]
        [InlineData("Sign-out prevents pending streams from restarting playback")]
        [InlineData("Sign-out clears private music and playback state")]
        [InlineData("Private responses arriving after sign-out cannot repopulate the library")]
        [InlineData("A delayed playlist detail response cannot repopulate private data after sign-out")]
        [InlineData("Account change invalidates a successful Home response before its UI-dispatched handler runs")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
