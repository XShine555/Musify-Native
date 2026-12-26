using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class OfflineSessionTests
    {
        [Fact]
        public async Task AnOnlineRestoreRemembersTheUser()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: null);

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Equal("user-1", rig.LastUsers.User?.Id);
            Assert.False(rig.Service.IsOfflineSession);
        }

        [Fact]
        public async Task AnOfflineRestoreContinuesWithTheLastKnownUser()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
            var changes = 0;
            rig.Service.CurrentUserChanged += (_, _) => changes++;

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Equal("user-1", rig.Service.CurrentUser?.Id);
            Assert.True(rig.Service.IsOfflineSession);
            Assert.Equal(1, changes);
            Assert.Equal(AuthenticationRig.StoredSession, await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Null(await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task AnOfflineRestoreWithoutAKnownUserStaysSignedOut()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: false, lastUser: null);

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.Null(rig.Service.CurrentUser);
            Assert.False(rig.Service.IsOfflineSession);
        }

        [Fact]
        public async Task TheOfflineSessionDoesNotRetryTheRefreshBeforeTheBackoffEnds()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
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
            var rig = await AuthenticationRig.CreateAsync(isOnline: false, lastUser: new AuthenticatedUser("user-1", "Test User"));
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
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: new AuthenticatedUser("user-1", "Test User"));
            rig.Network.UnreachablePath = "/userinfo";

            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            Assert.True(rig.Service.IsOfflineSession);
            Assert.EndsWith("refresh-2", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ARotatedRefreshTokenIsKeptWhenTheCallerGivesUpDuringTheExchange()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: null);
            using var caller = new CancellationTokenSource();
            rig.Network.CancelledDuringTokenExchange = caller;

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => rig.Service.RestoreSessionAsync(caller.Token));

            Assert.EndsWith("refresh-2", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DisposingTwiceIsHarmless()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: null);
            rig.Service.Dispose();

            var secondDisposal = Record.Exception(rig.Service.Dispose);

            Assert.Null(secondDisposal);
        }

        [Fact]
        public async Task SigningOutForgetsTheLastUser()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: null);
            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            await rig.Service.SignOutAsync(TestContext.Current.CancellationToken);

            Assert.Null(rig.LastUsers.User);
        }
    }
}
