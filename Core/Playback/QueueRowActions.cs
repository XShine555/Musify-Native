using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Playback
{
    // What a row of the queue does when it is used: the coordinator owns the queue, so it also plays its rows.
    sealed class QueueRowActions(PlaybackCoordinator playback, ITrackLikes likes) : ITrackActions
    {
        public bool CanSelectQueueEntry => playback.CanControlPlayback;

        public Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            playback.PlayTrackAsync(track, cancellationToken);

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            playback.SelectRemoteQueueEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            likes.ToggleAsync(track, cancellationToken);
    }
}
