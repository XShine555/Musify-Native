using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Auth;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Tests.Support
{
    static class AuthenticationServiceFactory
    {
        public static AuthenticationService Create(
            HttpClient httpClient,
            NativeAuthOptions options,
            ISecureSessionStore sessionStore,
            IAuthenticationRedirectFlow redirectFlow)
        {
            return new AuthenticationService(
                options,
                new OidcDiscovery(httpClient, options),
                new AuthorizationCallBack(options),
                new RefreshTokenStore(sessionStore, options, NullLogger<RefreshTokenStore>.Instance),
                new TokenEndpointClient(httpClient),
                new UserInfoClient(httpClient),
                redirectFlow,
                TestClock.Create(),
                NullLogger<AuthenticationService>.Instance);
        }
    }
}
