using System.Net;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class TokenRefreshTests
    {
        const int ConcurrentRequests = 5;

        static readonly TimeSpan _tokenLifetime = TimeSpan.FromMinutes(5);

        [Fact]
        public async Task AUsableTokenIsNotRefreshed()
        {
            var rig = await SignInAsync();

            var token = await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.Equal("access-1", token);
            Assert.Equal(1, rig.Identity.TokenRequestCount);
        }

        [Fact]
        public async Task AnExpiredTokenIsRefreshedWithTheLatestRefreshToken()
        {
            var rig = await SignInAsync();
            rig.Identity.RefreshToken = "refresh-3";
            rig.Time.Advance(_tokenLifetime);

            var token = await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.Equal("access-2", token);
            Assert.Equal("refresh-2", rig.Identity.RefreshTokenSent);
            Assert.EndsWith("refresh-3", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Equal("user-1", rig.Service.CurrentUser?.Id);
        }

        [Fact]
        public async Task ConcurrentRequestsShareOneRefresh()
        {
            var rig = await SignInAsync();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Identity.TokenGate = gate.Task;
            rig.Time.Advance(_tokenLifetime);

            var requests = Enumerable.Range(0, ConcurrentRequests)
                .Select(_ => rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken).AsTask())
                .ToArray();
            gate.SetResult();
            var tokens = await Task.WhenAll(requests);

            Assert.All(tokens, token => Assert.Equal("access-2", token));
            Assert.Equal(2, rig.Identity.TokenRequestCount);
        }

        [Fact]
        public async Task ARejectedRefreshSignsOutOnceAndForgetsTheSession()
        {
            var rig = await SignInAsync();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Identity.TokenGate = gate.Task;
            rig.Identity.TokenError = (HttpStatusCode.BadRequest, "invalid_grant");
            rig.Time.Advance(_tokenLifetime);
            var changes = 0;
            rig.Service.CurrentUserChanged += (_, _) => changes++;

            var requests = Enumerable.Range(0, ConcurrentRequests)
                .Select(_ => rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken).AsTask())
                .ToArray();
            gate.SetResult();
            var tokens = await Task.WhenAll(requests);

            Assert.All(tokens, Assert.Null);
            Assert.Null(rig.Service.CurrentUser);
            Assert.False(rig.Service.IsOfflineSession);
            Assert.Equal(1, changes);
            Assert.Equal(2, rig.Identity.TokenRequestCount);
            Assert.Null(await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
            Assert.Null(rig.LastUsers.User);
        }

        [Fact]
        public async Task AFailureOfTheSignInServiceKeepsTheSession()
        {
            var rig = await SignInAsync();
            rig.Identity.TokenError = (HttpStatusCode.ServiceUnavailable, null);
            rig.Time.Advance(_tokenLifetime);

            var token = await rig.Service.GetAccessTokenAsync(TestContext.Current.CancellationToken);

            Assert.Null(token);
            Assert.Equal("user-1", rig.Service.CurrentUser?.Id);
            Assert.True(rig.Service.IsOfflineSession);
            Assert.EndsWith("refresh-2", await rig.Store.LoadAsync(TestContext.Current.CancellationToken));
        }

        static async Task<AuthenticationRig> SignInAsync()
        {
            var rig = await AuthenticationRig.CreateAsync(isOnline: true, lastUser: null);
            await rig.Service.RestoreSessionAsync(TestContext.Current.CancellationToken);

            return rig;
        }
    }
}
