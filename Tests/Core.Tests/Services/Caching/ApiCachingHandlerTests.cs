using System.Net;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Tests.Services.Caching
{
    public sealed class ApiCachingHandlerTests
    {
        [Fact]
        public async Task AResponseIsServedFromTheCacheWhenTheNetworkFails()
        {
            var isOnline = true;
            await using var rig = new CachingRig(
                (_, _) => isOnline
                    ? Task.FromResult(CachingRig.Json("{\"name\":\"fresh\"}"))
                    : throw new HttpRequestException("offline"),
                signedIn: true);

            using var online = await rig.GetAsync("playlists/1");
            isOnline = false;
            using var offline = await rig.GetAsync("playlists/1");

            Assert.Equal("{\"name\":\"fresh\"}", await offline.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.True(rig.Connectivity.IsOffline);
        }

        [Fact]
        public async Task ReachingTheNetworkAgainClearsTheOfflineState()
        {
            var isOnline = false;
            await using var rig = new CachingRig(
                (_, _) => isOnline
                    ? Task.FromResult(CachingRig.Json("{}"))
                    : throw new HttpRequestException("offline"),
                signedIn: false);

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("tracks/1"));
            Assert.True(rig.Connectivity.IsOffline);

            isOnline = true;
            using var response = await rig.GetAsync("tracks/1");

            Assert.False(rig.Connectivity.IsOffline);
        }

        [Fact]
        public async Task ARequestWithoutACachedCopyStillFailsWhenTheNetworkFails()
        {
            await using var rig = new CachingRig((_, _) => throw new HttpRequestException("offline"), signedIn: true);

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("playlists/1"));
        }

        [Fact]
        public async Task AGatewayErrorFallsBackToTheCachedCopy()
        {
            var status = HttpStatusCode.OK;
            await using var rig = new CachingRig(
                (_, _) => Task.FromResult(status == HttpStatusCode.OK
                    ? CachingRig.Json("{\"id\":1}")
                    : new HttpResponseMessage(status)),
                signedIn: true);

            using var first = await rig.GetAsync("albums/1");
            status = HttpStatusCode.BadGateway;
            using var second = await rig.GetAsync("albums/1");

            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Equal("{\"id\":1}", await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ANotFoundResponseIsNeverServedFromTheCache()
        {
            var isFound = true;
            await using var rig = new CachingRig(
                (_, _) => Task.FromResult(isFound
                    ? CachingRig.Json("{}")
                    : new HttpResponseMessage(HttpStatusCode.NotFound)),
                signedIn: true);

            using var first = await rig.GetAsync("albums/1");
            isFound = false;
            using var second = await rig.GetAsync("albums/1");

            Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        }

        [Fact]
        public async Task StreamAndWriteRequestsBypassTheCache()
        {
            var calls = 0;
            await using var rig = new CachingRig(
                (_, _) =>
                {
                    calls++;
                    return calls <= 2 ? Task.FromResult(CachingRig.Json("{}")) : throw new HttpRequestException("offline");
                },
                signedIn: true);

            using var stream = await rig.GetAsync("tracks/1/stream");
            using var write = await rig.SendAsync(HttpMethod.Post, "playlists");

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("tracks/1/stream"));
            await Assert.ThrowsAsync<HttpRequestException>(() => rig.SendAsync(HttpMethod.Post, "playlists"));
        }

        [Fact]
        public async Task CachedResponsesBelongToTheAccountThatFetchedThem()
        {
            var isOnline = true;
            await using var rig = new CachingRig(
                (_, _) => isOnline
                    ? Task.FromResult(CachingRig.Json("{}"))
                    : throw new HttpRequestException("offline"),
                signedIn: true);

            using var online = await rig.GetAsync("users/me");
            isOnline = false;
            rig.Authentication.SetUser(new AuthenticatedUser("user-2", "Two"));

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("users/me"));
        }

        [Fact]
        public async Task SigningOutDeletesTheCachedResponsesOfTheAccount()
        {
            var isOnline = true;
            await using var rig = new CachingRig(
                (_, _) => isOnline
                    ? Task.FromResult(CachingRig.Json("{}"))
                    : throw new HttpRequestException("offline"),
                signedIn: true);

            using var online = await rig.GetAsync("users/me");
            rig.Authentication.SetUser(null);
            rig.Authentication.SetUser(new AuthenticatedUser("user-1", "One"));
            isOnline = false;

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("users/me"));
        }

        [Fact]
        public async Task AResponseThatArrivesAfterSigningOutIsNotKept()
        {
            var isOnline = true;
            var response = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            await using var rig = new CachingRig(
                (_, _) => isOnline ? response.Task : throw new HttpRequestException("offline"),
                signedIn: true);

            var pending = rig.GetAsync("users/me");
            rig.Authentication.SetUser(null);
            response.SetResult(CachingRig.Json("{}"));
            using var late = await pending;
            rig.Authentication.SetUser(new AuthenticatedUser("user-1", "One"));
            isOnline = false;

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync("users/me"));
        }

        [Fact]
        public async Task AnAnonymousResponseIsKeptWhenTheUserSignsInMeanwhile()
        {
            var isOnline = true;
            var response = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            await using var rig = new CachingRig(
                (_, _) => isOnline ? response.Task : throw new HttpRequestException("offline"),
                signedIn: false);

            var pending = rig.GetAsync("tracks/1");
            rig.Authentication.SetUser(new AuthenticatedUser("user-1", "One"));
            response.SetResult(CachingRig.Json("{}"));
            using var late = await pending;
            rig.Authentication.SetUser(null);
            isOnline = false;
            using var cached = await rig.GetAsync("tracks/1");

            Assert.Equal(HttpStatusCode.OK, cached.StatusCode);
        }

        [Theory]
        [InlineData("tracks?name=midnight&pageNumber=1")]
        [InlineData("users?usernameSearch=ava")]
        [InlineData("tracks/users/1?pageNumber=1&search=rain")]
        [InlineData("admin/tracks?pageNumber=1")]
        public async Task SearchAndAdministrationResponsesAreNotCached(string path)
        {
            var isOnline = true;
            await using var rig = new CachingRig(
                (_, _) => isOnline
                    ? Task.FromResult(CachingRig.Json("{}"))
                    : throw new HttpRequestException("offline"),
                signedIn: true);

            using var online = await rig.GetAsync(path);
            isOnline = false;

            await Assert.ThrowsAsync<HttpRequestException>(() => rig.GetAsync(path));
        }
    }
}
