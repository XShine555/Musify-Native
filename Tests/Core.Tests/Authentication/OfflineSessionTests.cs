using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class OfflineSessionTests
    {
        static readonly Uri _issuer = new Uri("https://idp.test/");

        const string ClientId = "native-client";

        static readonly string _stored = $"{_issuer.AbsoluteUri}\n{ClientId}\nrefresh-1";

        [Fact]
        public async Task AnOnlineRestoreRemembersTheUser()
        {
            var rig = await CreateRigAsync(isOnline: true, lastUser: null);

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Equal("user-1", rig.LastUsers.User?.Id);
            Assert.False(rig.Service.IsOfflineSession);
        }

        [Fact]
        public async Task AnOfflineRestoreContinuesWithTheLastKnownUser()
        {
            var rig = await CreateRigAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
            var changes = 0;
            rig.Service.CurrentUserChanged += (_, _) => changes++;

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Equal("user-1", rig.Service.CurrentUser?.Id);
            Assert.True(rig.Service.IsOfflineSession);
            Assert.Equal(1, changes);
            Assert.Equal(_stored, await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Null(await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task AnOfflineRestoreWithoutAKnownUserStaysSignedOut()
        {
            var rig = await CreateRigAsync(isOnline: false, lastUser: null);

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Null(rig.Service.CurrentUser);
            Assert.False(rig.Service.IsOfflineSession);
        }

        [Fact]
        public async Task TheOfflineSessionDoesNotRetryTheRefreshBeforeTheBackoffEnds()
        {
            var rig = await CreateRigAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);
            rig.Network.IsOnline = true;
            var requests = rig.Identity.RequestCount;

            var token = await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.Null(token);
            Assert.Equal(requests, rig.Identity.RequestCount);
        }

        [Fact]
        public async Task TheOfflineSessionRecoversAfterTheBackoffWhenTheNetworkReturns()
        {
            var rig = await CreateRigAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);
            rig.Network.IsOnline = true;
            rig.Time.Advance(TimeSpan.FromMinutes(1));

            var token = await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.Equal("access-1", token);
            Assert.False(rig.Service.IsOfflineSession);
            Assert.Equal("Test User", rig.Service.CurrentUser?.Name);
        }

        [Fact]
        public async Task ARotatedRefreshTokenIsKeptWhenTheProfileCannotBeRead()
        {
            var rig = await CreateRigAsync(isOnline: true, lastUser: new AuthenticatedUser("user-1", "Test User"));
            rig.Network.UnreachablePath = "/userinfo";

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Service.IsOfflineSession);
            Assert.EndsWith("refresh-2", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ARotatedRefreshTokenIsKeptWhenTheCallerGivesUpDuringTheExchange()
        {
            var rig = await CreateRigAsync(isOnline: true, lastUser: null);
            using var caller = new CancellationTokenSource();
            rig.Network.CancelledDuringTokenExchange = caller;

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => rig.Service.RestoreSessionAsync(caller.Token));

            Assert.EndsWith("refresh-2", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DisposingTwiceIsHarmless()
        {
            var rig = await CreateRigAsync(isOnline: true, lastUser: null);
            rig.Service.Dispose();

            var secondDisposal = Record.Exception(rig.Service.Dispose);

            Assert.Null(secondDisposal);
        }

        [Fact]
        public async Task SigningOutForgetsTheLastUser()
        {
            var rig = await CreateRigAsync(isOnline: true, lastUser: null);
            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            await rig.Service.SignOutAsync(TestContext.Current.CancellationToken);

            Assert.Null(rig.LastUsers.User);
        }

        static async Task<Rig> CreateRigAsync(bool isOnline, AuthenticatedUser? lastUser)
        {
            var options = new NativeAuthOptions
            {
                Issuer = _issuer,
                ClientId = ClientId,
                RedirectUri = new Uri("http://127.0.0.1:17453/callback"),
                Scope = "openid offline_access"
            };
            var identity = new FakeIdentityProvider { RefreshToken = "refresh-2" };
            var network = new SwitchableHandler(identity) { IsOnline = isOnline };
            var store = new MemorySessionStore();
            await store.SaveAsync(_stored, TestContext.Current.CancellationToken);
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

            return new Rig(service, store, lastUsers, identity, network, time);
        }

        sealed record Rig(
            AuthenticationService Service,
            MemorySessionStore Store,
            MemoryLastUserStore LastUsers,
            FakeIdentityProvider Identity,
            SwitchableHandler Network,
            Microsoft.Extensions.Time.Testing.FakeTimeProvider Time);

        sealed class SwitchableHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
        {
            public bool IsOnline { get; set; }

            public string? UnreachablePath { get; set; }

            public CancellationTokenSource? CancelledDuringTokenExchange { get; set; }

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = request.RequestUri?.AbsolutePath;
                if (!IsOnline || path == UnreachablePath)
                    throw new HttpRequestException("offline");

                if (path == "/token" && CancelledDuringTokenExchange != null)
                    await CancelledDuringTokenExchange.CancelAsync();

                return await base.SendAsync(request, cancellationToken);
            }
        }
    }
}
