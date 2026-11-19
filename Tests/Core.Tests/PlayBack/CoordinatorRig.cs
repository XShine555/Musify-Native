using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack
{
    /// <summary>
    /// Wires a <see cref="CoordinatorHarness"/> to an in-memory API and, optionally, a scripted remote queue. Anonymous
    /// and signed-in variants share one shape so tests read the same way for both.
    /// </summary>
    sealed class CoordinatorRig : IAsyncDisposable
    {
        readonly HttpClient? _remoteHttp;

        CoordinatorRig(
            LibraryServer server,
            HttpClient http,
            MusifyApiClient api,
            TestAuthentication authentication,
            SessionState session,
            RemoteQueueClient? remote,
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

        public RemoteQueueClient? Remote { get; }

        public CoordinatorHarness Harness { get; }

        public PlaybackCoordinator Coordinator => Harness.Coordinator;

        public RecordingMediaPlayback Playback => Harness.Playback;

        /// <summary>Creates the graph. Pass <paramref name="queueHandler"/> to give the coordinator a scripted remote queue.</summary>
        public static CoordinatorRig Create(bool signedIn, RemoteQueueHandler? queueHandler,
            IUiDispatcher? dispatcher, LibraryServer? server)
        {
            server ??= new LibraryServer();
            var http = new HttpClient(server);
            var authentication = new TestAuthentication(
                signedIn ? new AuthenticatedUser(LibraryServer.OwnerId, "Owner") : null);
            var options = new MusifyApiOptions(new Uri("https://musify.test/api/"));
            var api = new MusifyApiClient(http, options, authentication);
            var session = new SessionState(authentication);

            HttpClient? remoteHttp = null;
            RemoteQueueClient? remote = null;
            if (queueHandler != null)
            {
                remoteHttp = new HttpClient(queueHandler);
                remote = new RemoteQueueClient(remoteHttp, options, authentication);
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
