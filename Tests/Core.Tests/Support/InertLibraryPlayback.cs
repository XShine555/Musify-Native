using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class InertLibraryPlayback : ILibraryPlayback
    {
        public bool CanControlPlayback => true;

        public Task PlayTrackAsync(TrackViewModel track) => Task.CompletedTask;

        public Task PlayCollectionAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PlayFavoritesAsync() => Task.CompletedTask;

        public Task SelectQueueEntryAsync(Guid queueEntryId) => Task.CompletedTask;
    }
}
