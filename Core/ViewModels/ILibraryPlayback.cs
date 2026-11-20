namespace Musify.Native.Core.ViewModels
{
    public interface ILibraryPlayback
    {
        bool CanControlPlayback { get; }

        Task PlayTrackAsync(TrackViewModel track);

        Task PlayCollectionAsync(CollectionViewModel collection, CancellationToken cancellationToken);

        Task PlayFavoritesAsync();

        Task SelectQueueEntryAsync(Guid queueEntryId);
    }
}
