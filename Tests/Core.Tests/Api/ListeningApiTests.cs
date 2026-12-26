using Musify.Native.Core.Errors;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class ListeningApiTests
    {
        [Fact]
        public async Task TheListeningDataOfAUserIsNotRequestedWithoutASession()
        {
            var server = new LibraryServer();
            using var http = new HttpClient(server);
            var api = TestApi.CreateApi(http, new TestAuthentication(null));

            await Assert.ThrowsAsync<SignInRequiredException>(() => api.Listening.GetListeningHistoryAsync(
                LibraryServer.OwnerId,
                TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<SignInRequiredException>(() => api.Listening.GetListeningStatsAsync(
                LibraryServer.OwnerId,
                TestContext.Current.CancellationToken));

            Assert.Empty(server.Requests);
        }
    }
}
