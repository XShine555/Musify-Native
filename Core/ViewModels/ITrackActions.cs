namespace Musify.Native.Core.ViewModels
{
    public interface ITrackActions
    {
        Task PlayAsync(TrackViewModel track);

        Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task SelectQueueEntryAsync(Guid queueEntryId);

        bool CanSelectQueueEntry { get; }
    }
}
