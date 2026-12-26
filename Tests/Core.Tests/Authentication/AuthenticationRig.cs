using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Authentication
{
    sealed record AuthenticationRig(
        AuthenticationService Service,
        MemorySessionStore Store,
        MemoryLastUserStore LastUsers,
        FakeIdentityProvider Identity,
        SwitchableNetworkHandler Network,
        FakeTimeProvider Time)
    {
        const string ClientId = "native-client";

        static readonly Uri _issuer = new Uri("https://idp.test/");

        public static string StoredSession { get; } = $"{_issuer.AbsoluteUri}\n{ClientId}\nrefresh-1";

        public static async Task<AuthenticationRig> CreateAsync(bool isOnline, AuthenticatedUser? lastUser)
        {
            var options = new NativeAuthOptions
            {
                Issuer = _issuer,
                ClientId = ClientId,
                RedirectUri = new Uri("http://127.0.0.1:17453/callback"),
                Scope = "openid offline_access"
            };
            var identity = new FakeIdentityProvider { RefreshToken = "refresh-2" };
            var network = new SwitchableNetworkHandler(identity) { IsOnline = isOnline };
            var store = new MemorySessionStore();
            await store.SaveAsync(StoredSession, TestContext.Current.CancellationToken);
            var lastUsers = new MemoryLastUserStore();
            if (lastUser != null)
                await lastUsers.SaveAsync(lastUser, TestContext.Current.CancellationToken);

            var time = TestClock.Create();
            var service = AuthenticationServiceFactory.Create(
                new HttpClient(network),
                options,
                store,
                new UnusedRedirectFlow(),
                lastUsers,
                time);

            return new AuthenticationRig(service, store, lastUsers, identity, network, time);
        }
    }
}
