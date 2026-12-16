namespace Musify.Native.Core.ViewModels
{
    public interface ITrackActions
    {
        Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken);

        bool CanSelectQueueEntry { get; }
    }
}
