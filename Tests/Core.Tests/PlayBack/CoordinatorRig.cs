using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    sealed class CoordinatorRig : IAsyncDisposable
    {
        readonly HttpClient? _remoteHttp;

        CoordinatorRig(
            LibraryServer server,
            HttpClient http,
            MusifyApiClient api,
            TestAuthentication authentication,
            SessionState session,
            IRemoteQueue remote,
            HttpClient? remoteHttp,
            CoordinatorHarness harness)
        {
            Server = server;
            Http = http;
            Api = api;
            Authentication = authentication;
            Session = session;
            Remote = remote;
            _remoteHttp = remoteHttp;
            Harness = harness;
        }

        public LibraryServer Server { get; }

        public HttpClient Http { get; }

        public MusifyApiClient Api { get; }

        public TestAuthentication Authentication { get; }

        public SessionState Session { get; }

        public IRemoteQueue Remote { get; }

        public CoordinatorHarness Harness { get; }

        public PlayBackCoordinator Coordinator => Harness.Coordinator;

        public FakeTimeProvider Time => Harness.Time;

        public RecordingMediaPlayBack PlayBack => Harness.PlayBack;

        public static CoordinatorRig Create(bool signedIn, RemoteQueueHandler? queueHandler,
            IUiDispatcher? dispatcher, LibraryServer? server)
        {
            server ??= new LibraryServer();
            var http = new HttpClient(server);
            var authentication = new TestAuthentication(
                signedIn ? new AuthenticatedUser(LibraryServer.OwnerId, "Owner") : null);
            var options = new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") };
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                options,
                authentication,
                NullLoggerFactory.Instance);
            var session = new SessionState(authentication, NullLogger<SessionState>.Instance);

            HttpClient? remoteHttp = null;
            IRemoteQueue remote = new LocalOnlyQueue();
            if (queueHandler != null)
            {
                remoteHttp = new HttpClient(queueHandler);
                remote = new RemoteQueueClient(
                    remoteHttp,
                    options,
                    authentication,
                    TestDevice.Create(),
                    new NoPlayBackPresence(),
                    NullLogger<RemoteQueueClient>.Instance);
            }

            var harness = new CoordinatorHarness(api, new RecordingMediaPlayBack(), session, remote, dispatcher);
            return new CoordinatorRig(server, http, api, authentication, session, remote, remoteHttp, harness);
        }

        public async ValueTask DisposeAsync()
        {
            await Harness.DisposeAsync();
            Session.Dispose();
            _remoteHttp?.Dispose();
            Http.Dispose();
        }
    }
}
