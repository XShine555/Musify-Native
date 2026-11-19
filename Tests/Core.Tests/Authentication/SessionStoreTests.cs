using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class SessionStoreTests(SessionStoreFixture fixture) : IClassFixture<SessionStoreFixture>
    {
        [Theory]
        [InlineData("Stored session restores the user")]
        [InlineData("Restore redeems the stored refresh token")]
        [InlineData("Rotated refresh token is persisted")]
        [InlineData("Restored session provides an access token")]
        [InlineData("Restore runs once")]
        [InlineData("Sign-out clears the stored session")]
        [InlineData("Rejected refresh token is discarded")]
        [InlineData("Transient provider failure keeps the stored token")]
        [InlineData("Token saved for another client registration is never redeemed")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
