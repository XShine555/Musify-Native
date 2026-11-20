using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Session;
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

        public PlaybackCoordinator Coordinator => Harness.Coordinator;

        public RecordingMediaPlayback Playback => Harness.Playback;

        public static CoordinatorRig Create(bool signedIn, RemoteQueueHandler? queueHandler,
            IUiDispatcher? dispatcher, LibraryServer? server)
        {
            server ??= new LibraryServer();
            var http = new HttpClient(server);
            var authentication = new TestAuthentication(
                signedIn ? new AuthenticatedUser(LibraryServer.OwnerId, "Owner") : null);
            var options = new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") };
            var api = new MusifyApiClient(http, options, authentication, NullLogger<MusifyApiClient>.Instance);
            var session = new SessionState(authentication);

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
                    new NoPlaybackPresence(),
                    NullLogger<RemoteQueueClient>.Instance);
            }

            var harness = new CoordinatorHarness(api, new RecordingMediaPlayback(), session, remote, dispatcher);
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
