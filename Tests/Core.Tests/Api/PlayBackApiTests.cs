using System.Net;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class PlayBackApiTests
    {
        [Fact]
        public async Task TheQueueIsNotRequestedWithoutATokenWhileOffline()
        {
            var requests = 0;
            using var http = CreateClient(() =>
            {
                requests++;

                return RemoteQueueSnapshots.Respond(RemoteQueueSnapshots.Create(1, null));
            });
            var api = TestRemoteQueue.CreateApi(http, new OfflineTokenProvider());

            await Assert.ThrowsAsync<HttpRequestException>(
                () => api.GetQueueAsync(TestContext.Current.CancellationToken));

            Assert.Equal(0, requests);
        }

        [Fact]
        public async Task ARejectedCommandIsNotSentAgain()
        {
            var requests = 0;
            using var http = CreateClient(() =>
            {
                requests++;

                return new HttpResponseMessage(HttpStatusCode.Conflict);
            });
            var api = TestRemoteQueue.CreateApi(http, TestApi.CreateAuthentication("owner"));
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 1, Guid.NewGuid(), new ClearPlayBackOperation());

            var error = await Assert.ThrowsAsync<MusifyApiException>(
                () => api.ExecuteAsync(command, TestContext.Current.CancellationToken));

            Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
            Assert.Equal(1, requests);
        }

        [Fact]
        public async Task AnUnnamedDeviceIsRejected()
        {
            using var http = CreateClient(() => TestResponses.JsonText(
                "[{\"id\":\"0d000000-0000-0000-0000-000000000002\",\"name\":\" \",\"type\":\"Web\",\"isActive\":true}]",
                HttpStatusCode.OK));
            var api = TestRemoteQueue.CreateApi(http, TestApi.CreateAuthentication("owner"));

            await Assert.ThrowsAsync<InvalidDataException>(
                () => api.GetDevicesAsync(TestContext.Current.CancellationToken));
        }

        static HttpClient CreateClient(Func<HttpResponseMessage> respond) =>
            new HttpClient(new RemoteQueueHandler { Handle = (_, _, _) => Task.FromResult(respond()) });

        sealed class OfflineTokenProvider : IAccessTokenProvider
        {
            public bool IsOfflineSession => true;

            public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
                ValueTask.FromResult<string?>(null);
        }
    }
}
