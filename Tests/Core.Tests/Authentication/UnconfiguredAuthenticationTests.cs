using Musify.Native.Core.Authentication;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class UnconfiguredAuthenticationTests
    {
        [Fact]
        public async Task IsNotConfiguredAndHasNoUserOrToken()
        {
            var authentication = new UnconfiguredAuthentication();

            var token = await authentication.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.False(authentication.IsConfigured);
            Assert.Null(authentication.CurrentUser);
            Assert.Null(token);
        }

        [Fact]
        public async Task SignInExplainsHowToConfigureIt()
        {
            var authentication = new UnconfiguredAuthentication();

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => authentication.SignInAsync(TestContext.Current.CancellationToken));

            Assert.Contains("Auth:Issuer", exception.Message, StringComparison.Ordinal);
        }
    }
}
