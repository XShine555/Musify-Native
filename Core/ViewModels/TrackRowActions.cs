namespace Musify.Native.Core.ViewModels
{
    public sealed class TrackRowActions(ILibraryPlayBack playBack, ITrackLikes likes) : ITrackActions
    {
        public Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            playBack.PlayTrackAsync(track, cancellationToken);

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            playBack.SelectRemoteQueueEntryAsync(queueEntryId, cancellationToken);

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            likes.ToggleAsync(track, cancellationToken);
    }
}
