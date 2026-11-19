using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    /// <summary>
    /// A <see cref="PlaybackCoordinator"/> built directly from its delegates, so playback rules can be tested without
    /// the rest of the view-model graph. Errors, error clearing and remote session resets are recorded for assertions.
    /// </summary>
    public sealed class CoordinatorHarness : IAsyncDisposable
    {
        public CoordinatorHarness(MusifyApiClient? api, RecordingMediaPlayback playback, SessionState session,
            RemoteQueueClient? remoteQueue, IUiDispatcher? dispatcher)
        {
            Playback = playback;
            Session = session;
            Dispatcher = dispatcher as QueuedDispatcher;

            Coordinator = new PlaybackCoordinator(
                api,
                playback,
                session,
                remoteQueue,
                dispatcher ?? new ImmediateUiDispatcher(),
                (action, token) => action(token),
                Errors.Add,
                () => ClearErrorCount++,
                ErrorMessages.Add,
                () => Sources,
                CreateQueueTrack,
                () => RemoteSessionResets++,
                TestClock.Create());
        }

        public PlaybackCoordinator Coordinator { get; }

        public RecordingMediaPlayback Playback { get; }

        public SessionState Session { get; }

        public QueuedDispatcher? Dispatcher { get; }

        public List<Exception> Errors { get; } = [];

        public List<string> ErrorMessages { get; } = [];

        public int ClearErrorCount { get; private set; }

        public int RemoteSessionResets { get; private set; }

        /// <summary>Track sources searched when the coordinator builds a local queue from a row the user chose.</summary>
        public List<IEnumerable<TrackViewModel>> Sources { get; } = [];

        /// <summary>Creates a playable catalog row. Its status controls whether the coordinator will play it.</summary>
        public static TrackViewModel Row(int id, string status, double duration) =>
            new TrackViewModel(
                TestData.Track(id, owner: "owner", title: null) with { AudioStatus = status, Duration = duration },
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                isLiked: false,
                coverUrl: null,
                queueEntryId: null,
                selectQueueEntry: null,
                canSelectQueueEntry: null);

        public async ValueTask DisposeAsync() => await Coordinator.DisposeAsync();

        static TrackViewModel CreateQueueTrack(PlaybackQueueEntry entry, PlaybackTrack track) =>
            new TrackViewModel(new Track(track.Id, track.Title, track.Artist, "Completed", track.DurationSeconds, 0, DateTime.UnixEpoch,
                    DateTime.UnixEpoch, track.ArtistUserId, [], IsExplicit: false),
                _ => Task.CompletedTask, _ => Task.CompletedTask, queueEntryId: entry.Id,
                selectQueueEntry: _ => Task.CompletedTask, canSelectQueueEntry: () => true, isLiked: false, coverUrl: null);
    }
}
