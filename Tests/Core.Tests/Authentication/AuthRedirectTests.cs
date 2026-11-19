using Musify.Native.Core.Tests.Scenarios;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class AuthRedirectTests(AuthRedirectFixture fixture) : IClassFixture<AuthRedirectFixture>
    {
        [Theory]
        [InlineData("Valid redirect completes sign-in")]
        [InlineData("Redirect flow receives the existing five-minute timeout")]
        [InlineData("Authorization code reaches the token endpoint")]
        [InlineData("Callback code is exchanged as an authorization-code grant")]
        [InlineData("Token exchange keeps the registered redirect URI")]
        [InlineData("Authorization request and code exchange preserve PKCE S256")]
        [InlineData("Successful sign-in persists the refresh token")]
        [InlineData("Callback with mismatched state is rejected before token exchange")]
        [InlineData("Callback with mismatched redirect is rejected before token exchange")]
        [InlineData("Cancellation during redirect does not exchange a token")]
        public void ScenarioCheckPasses(string name) => fixture.AssertPassed(name);
    }
}
