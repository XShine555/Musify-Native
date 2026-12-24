using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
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

        public CoordinatorHarness(IMusifyApi api, RecordingMediaPlayBack playBack, SessionState session,
            IRemoteQueue remoteQueue, IUiDispatcher? dispatcher)
        {
            PlayBack = playBack;
            Session = session;
            Dispatcher = dispatcher as QueuedDispatcher;
            Background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            Time = TestClock.Create();
            _store = new LibraryStore(api, session, NullLogger<LibraryStore>.Instance);
            var loading = new DirectLoadingScope();
            var rows = new TrackRowRegistry();

            var uiDispatcher = dispatcher ?? new ImmediateUiDispatcher();

            Player = new TrackPlayer(api, playBack, NowPlaying, session, Background, Reporter, Time);
            DeviceDirectory = new PlayBackDeviceDirectory(remoteQueue.DeviceId);
            RemotePlayBack = new RemotePlayBack(
                remoteQueue,
                Player,
                NowPlaying,
                Queue,
                DeviceDirectory,
                PlayBackSources,
                new QueueTrackFactory(api, _store, rows),
                new TrackLikes(session, _store, loading, rows),
                session,
                uiDispatcher,
                Background,
                Reporter,
                loading,
                Time,
                NullLogger<RemotePlayBack>.Instance);
            QueueEditor = new RemoteQueueEditor(RemotePlayBack, Queue);
            Devices = new RemotePlayBackDevices(
                RemotePlayBack,
                remoteQueue,
                DeviceDirectory,
                session,
                uiDispatcher,
                Background,
                Reporter,
                loading);
            Coordinator = new PlayBackCoordinator(
                playBack,
                Player,
                NowPlaying,
                Queue,
                new AnonymousPlayBack(Player, NowPlaying, Queue),
                RemotePlayBack,
                remoteQueue,
                session,
                Background);
        }

        public PlayBackCoordinator Coordinator { get; }

        public TrackPlayer Player { get; }

        public NowPlaying NowPlaying { get; } = new NowPlaying();

        public PlayBackQueue Queue { get; } = new PlayBackQueue();

        public RemotePlayBack RemotePlayBack { get; }

        public RemoteQueueEditor QueueEditor { get; }

        public RemotePlayBackDevices Devices { get; }

        public PlayBackDeviceDirectory DeviceDirectory { get; }

        public FakeTimeProvider Time { get; }

        public RecordingMediaPlayBack PlayBack { get; }

        public SessionState Session { get; }

        public QueuedDispatcher? Dispatcher { get; }

        public RecordingErrorReporter Reporter { get; } = new RecordingErrorReporter();

        public PlayBackSources PlayBackSources { get; } = new PlayBackSources();

        public List<Exception> Errors => Reporter.Reported;

        public List<string> ErrorMessages => Reporter.Messages;

        public int ClearErrorCount => Reporter.ClearCount;

        public static TrackViewModel Row(int id, TrackAudioStatus status, double duration) =>
            new TrackViewModel(
                TestData.Track(id, owner: "owner", title: null) with { AudioStatus = status, Duration = duration },
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null));

        public BackgroundWork Background { get; }

        public async ValueTask DisposeAsync()
        {
            Devices.Dispose();
            await Coordinator.DisposeAsync();
            await Background.DisposeAsync();
            _store.Dispose();
        }
    }
}
