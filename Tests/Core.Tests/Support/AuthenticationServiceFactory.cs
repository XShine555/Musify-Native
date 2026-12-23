using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Tests.Support
{
    static class AuthenticationServiceFactory
    {
        public static AuthenticationService Create(
            HttpClient httpClient,
            NativeAuthOptions options,
            ISecureSessionStore sessionStore,
            IAuthenticationRedirectFlow redirectFlow) =>
            Create(httpClient, options, sessionStore, redirectFlow, new MemoryLastUserStore(), TestClock.Create());

        public static AuthenticationService Create(
            HttpClient httpClient,
            NativeAuthOptions options,
            ISecureSessionStore sessionStore,
            IAuthenticationRedirectFlow redirectFlow,
            ILastUserStore lastUsers,
            TimeProvider time)
        {
            return new AuthenticationService(
                options,
                new OidcDiscovery(httpClient, options),
                new AuthorizationCallback(options),
                new RefreshTokenStore(sessionStore, options, NullLogger<RefreshTokenStore>.Instance),
                new TokenEndpointClient(httpClient, options),
                new UserInfoClient(httpClient),
                lastUsers,
                redirectFlow,
                time,
                NullLogger<AuthenticationService>.Instance);
        }
    }
}
