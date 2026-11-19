using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Auth;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class SessionStoreFixture : ScenarioFixture
    {
        static readonly Uri _issuer = new Uri("https://idp.test/");

        const string ClientId = "native-client";

        protected override async Task RunAsync()
        {
            var options = new NativeAuthOptions(
                _issuer,
                ClientId,
                new Uri("http://127.0.0.1:17453/callback"),
                "openid offline_access",
                AllowInsecureHttp: false);
            var stored = $"{_issuer.AbsoluteUri}\n{ClientId}\nrefresh-1";

            var handler = new FakeIdentityProvider { RefreshToken = "refresh-2" };
            var store = new MemorySessionStore();
            await store.SaveAsync(stored, cancellationToken: TestContext.Current.CancellationToken);
            var service = new AuthenticationService(new HttpClient(handler), options, store, redirectFlow: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);
            var changes = 0;
            service.CurrentUserChanged += (_, _) => changes++;

            await service.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(service.CurrentUser?.Id == "user-1" && changes == 1, "Stored session restores the user");
            Check(handler.RefreshTokenSent == "refresh-1", "Restore redeems the stored refresh token");
            Check(
                await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken)
                    == $"{_issuer.AbsoluteUri}\n{ClientId}\nrefresh-2",
                "Rotated refresh token is persisted");
            Check(await service.GetAccessTokenAsync(cancellationToken: TestContext.Current.CancellationToken) == "access-1",
                "Restored session provides an access token");

            var requests = handler.RequestCount;

            await service.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(handler.RequestCount == requests, "Restore runs once");

            await service.SignOutAsync(cancellationToken: TestContext.Current.CancellationToken);
            Check(await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken) == null,
                "Sign-out clears the stored session");

            handler = new FakeIdentityProvider
            {
                TokenError = (System.Net.HttpStatusCode.BadRequest, "invalid_grant"),
                RefreshToken = "refresh-2"
            };

            store = new MemorySessionStore();
            await store.SaveAsync(stored, cancellationToken: TestContext.Current.CancellationToken);
            service = new AuthenticationService(new HttpClient(handler), options, store, redirectFlow: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);

            await service.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(
                service.CurrentUser == null
                    && await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken) == null,
                "Rejected refresh token is discarded");

            handler = new FakeIdentityProvider
            {
                TokenError = (System.Net.HttpStatusCode.ServiceUnavailable, null),
                RefreshToken = "refresh-2"
            };

            store = new MemorySessionStore();
            await store.SaveAsync(stored, cancellationToken: TestContext.Current.CancellationToken);
            service = new AuthenticationService(new HttpClient(handler), options, store, redirectFlow: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);

            await service.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(
                service.CurrentUser == null
                    && await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken) == stored,
                "Transient provider failure keeps the stored token");

            handler = new FakeIdentityProvider { RefreshToken = "refresh-2" };
            store = new MemorySessionStore();
            await store.SaveAsync(
                $"{_issuer.AbsoluteUri}\nother-client\nrefresh-1",
                cancellationToken: TestContext.Current.CancellationToken);
            service = new AuthenticationService(new HttpClient(handler), options, store, redirectFlow: null, timeProvider: TestClock.Create(), logger: NullLogger<AuthenticationService>.Instance);

            await service.RestoreSessionAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(
                service.CurrentUser == null
                    && handler.RequestCount == 0
                    && await store.LoadAsync(cancellationToken: TestContext.Current.CancellationToken) == null,
                "Token saved for another client registration is never redeemed");
        }
    }
}
