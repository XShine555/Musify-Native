using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class RemotePlaybackTests(RemotePlaybackFixture fixture) : IClassFixture<RemotePlaybackFixture>
    {
        [Theory]
        [InlineData("Remote playback initializes with the catalog")]
        [InlineData("Restoring a shared queue displays its track without starting audio")]
        [InlineData("A different active device requires explicit playback takeover")]
        [InlineData("Seeking cannot change another device's playback")]
        [InlineData("Taking over a paused session preserves its paused state")]
        [InlineData("Taking over a paused session never briefly starts native audio")]
        [InlineData("Seeking is bound to the current queue entry")]
        [InlineData("Owned seeking updates the authoritative queue and the visible position")]
        [InlineData("A paused restored session starts real audio when Play is requested")]
        [InlineData("Signing out cancels remote playback and clears the visible queue")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
