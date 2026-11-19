using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Features.Profile
{
    public sealed class ProfileViewModelTests(ProfileViewModelFixture fixture) : IClassFixture<ProfileViewModelFixture>
    {
        [Theory]
        [InlineData("Open profile command requires a user summary")]
        [InlineData("Newest profile request applies its result")]
        [InlineData("Successful superseded profile response cannot replace the newest result")]
        [InlineData("A failed superseded profile request leaves the newer profile visible")]
        [InlineData("Superseded profile failure retains the existing global error behavior")]
        [InlineData("Follow updates profile state, follower count, and search result state")]
        [InlineData("Unfollow restores profile and search result state")]
        [InlineData("Account change queues library and shell updates for UI dispatch")]
        [InlineData("Successful account-stale profile response is rejected before UI dispatch")]
        [InlineData("Second account change queues library and shell updates for UI dispatch")]
        [InlineData("Stale account failure leaves the prior profile state untouched")]
        [InlineData("Account change suppresses stale profile errors before UI dispatch")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
