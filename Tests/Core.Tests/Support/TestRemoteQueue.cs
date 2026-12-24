using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Tests.Support
{
    static class TestRemoteQueue
    {
        public static RemoteQueueClient Create(HttpClient http, IAuthenticationSession authentication) =>
            Create(http, authentication, new NoPlayBackPresence());

        public static RemoteQueueClient Create(
            HttpClient http,
            IAuthenticationSession authentication,
            IPlayBackPresence presence) =>
            Create(
                http,
                authentication,
                new SessionState(authentication, NullLogger<SessionState>.Instance),
                presence);

        public static RemoteQueueClient Create(
            HttpClient http,
            IAuthenticationSession authentication,
            SessionState session,
            IPlayBackPresence presence) =>
            new RemoteQueueClient(
                CreateApi(http, authentication),
                session,
                TestDevice.Create(),
                presence,
                NullLogger<RemoteQueueClient>.Instance);

        public static PlayBackApi CreateApi(HttpClient http, IAccessTokenProvider tokenProvider) => new PlayBackApi(
            http,
            TestApi.StorageClient,
            new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
            tokenProvider,
            NullLoggerFactory.Instance);
    }
}
