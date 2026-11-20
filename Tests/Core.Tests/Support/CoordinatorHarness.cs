using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class CoordinatorHarness : IAsyncDisposable
    {
        public CoordinatorHarness(IMusifyApi api, RecordingMediaPlayback playback, SessionState session,
            IRemoteQueue remoteQueue, IUiDispatcher? dispatcher)
        {
            Playback = playback;
            Session = session;
            Dispatcher = dispatcher as QueuedDispatcher;
            Background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);

            Coordinator = new PlaybackCoordinator(
                api,
                playback,
                session,
                remoteQueue,
                dispatcher ?? new ImmediateUiDispatcher(),
                Background,
                (action, token) => action(token),
                Errors.Add,
                () => ClearErrorCount++,
                ErrorMessages.Add,
                () => Sources,
                CreateQueueTrack,
                () => RemoteSessionResets++,
                TestClock.Create(), NullLogger<PlaybackCoordinator>.Instance);
        }

        public PlaybackCoordinator Coordinator { get; }

        public RecordingMediaPlayback Playback { get; }

        public SessionState Session { get; }

        public QueuedDispatcher? Dispatcher { get; }

        public List<Exception> Errors { get; } = [];

        public List<string> ErrorMessages { get; } = [];

        public int ClearErrorCount { get; private set; }

        public int RemoteSessionResets { get; private set; }

        public List<IEnumerable<TrackViewModel>> Sources { get; } = [];

        public static TrackViewModel Row(int id, TrackAudioStatus status, double duration) =>
            new TrackViewModel(
                TestData.Track(id, owner: "owner", title: null) with { AudioStatus = status, Duration = duration },
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, CoverUrl: null, QueueEntryId: null));

        public BackgroundWork Background { get; }

        public async ValueTask DisposeAsync()
        {
            await Coordinator.DisposeAsync();
            await Background.DisposeAsync();
        }

        static TrackViewModel CreateQueueTrack(PlaybackQueueEntry entry, PlaybackTrack track) =>
            new TrackViewModel(new Track(track.Id, track.Title, track.Artist, TrackAudioStatus.Completed, track.DurationSeconds, 0, DateTime.UnixEpoch,
                    DateTime.UnixEpoch, track.ArtistUserId, [], IsExplicit: false),
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, CoverUrl: null, QueueEntryId: entry.Id));
    }
}
