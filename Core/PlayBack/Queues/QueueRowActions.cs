using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    sealed class QueueRowActions(PlayBackCoordinator playBack, ITrackLikes likes) : ITrackActions
    {
        public bool CanSelectQueueEntry => playBack.CanControlPlayBack;

        public Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            playBack.PlayTrackAsync(track, cancellationToken);

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            playBack.SelectRemoteQueueEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            likes.ToggleAsync(track, cancellationToken);
    }
}
