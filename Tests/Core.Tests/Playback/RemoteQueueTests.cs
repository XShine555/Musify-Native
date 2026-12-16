using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class RemoteQueueTests(RemoteQueueFixture fixture) : IClassFixture<RemoteQueueFixture>
    {
        [Theory]
        [InlineData("Remote restore does not claim another device's playback")]
        [InlineData("Uncertain playback delivery retries the identical command ID and payload")]
        [InlineData("Playback commands use the backend polymorphic contract and expected version")]
        [InlineData("Conflicted queue advancement reloads without replaying the mutation")]
        [InlineData("Absolute playback controls retry once against refreshed state")]
        [InlineData("HTTP timeout recovery preserves command identity")]
        [InlineData("Changing account discards the previous account's queue version")]
        [InlineData("Sign-out cancels old-account queue requests and clears private snapshots")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
