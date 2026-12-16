using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Playback;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class CoordinatorHarness : IAsyncDisposable
    {
        readonly LibraryStore _store;

        public CoordinatorHarness(IMusifyApi api, RecordingMediaPlayback playback, SessionState session,
            IRemoteQueue remoteQueue, IUiDispatcher? dispatcher)
            : this(api, playback, session, remoteQueue, dispatcher, new ScriptedRandomSource())
        {
        }

        public CoordinatorHarness(IMusifyApi api, RecordingMediaPlayback playback, SessionState session,
            IRemoteQueue remoteQueue, IUiDispatcher? dispatcher, IRandomSource random)
        {
            Playback = playback;
            Session = session;
            Dispatcher = dispatcher as QueuedDispatcher;
            Background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            Time = TestClock.Create();
            _store = new LibraryStore(api, session, NullLogger<LibraryStore>.Instance);
            var loading = new DirectLoadingScope();
            var rows = new TrackRowRegistry();

            Coordinator = new PlaybackCoordinator(
                api,
                playback,
                session,
                remoteQueue,
                dispatcher ?? new ImmediateUiDispatcher(),
                Background,
                Reporter,
                loading,
                PlaybackSources,
                new QueueTrackFactory(api, _store, rows),
                new TrackLikes(session, _store, loading, rows),
                random,
                Time,
                NullLogger<PlaybackCoordinator>.Instance);
            Coordinator.RemoteSessionReset += () => RemoteSessionResets++;
        }

        public PlaybackCoordinator Coordinator { get; }

        public FakeTimeProvider Time { get; }

        public RecordingMediaPlayback Playback { get; }

        public SessionState Session { get; }

        public QueuedDispatcher? Dispatcher { get; }

        public RecordingErrorReporter Reporter { get; } = new RecordingErrorReporter();

        public ListPlaybackSources PlaybackSources { get; } = new ListPlaybackSources();

        public List<Exception> Errors => Reporter.Reported;

        public List<string> ErrorMessages => Reporter.Messages;

        public int ClearErrorCount => Reporter.ClearCount;

        public int RemoteSessionResets { get; private set; }

        public List<IEnumerable<TrackViewModel>> Sources => PlaybackSources.Lists;

        public static TrackViewModel Row(int id, TrackAudioStatus status, double duration) =>
            new TrackViewModel(
                TestData.Track(id, owner: "owner", title: null) with { AudioStatus = status, Duration = duration },
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null));

        public BackgroundWork Background { get; }

        public async ValueTask DisposeAsync()
        {
            await Coordinator.DisposeAsync();
            await Background.DisposeAsync();
            _store.Dispose();
        }
    }
}
