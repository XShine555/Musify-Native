using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    sealed class QueueRowActions(RemotePlayBack playBack, ITrackLikes likes) : ITrackActions
    {
        public Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            playBack.PlayTrackAsync(track, cancellationToken);

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            playBack.SelectEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            likes.ToggleAsync(track, cancellationToken);
    }
}
