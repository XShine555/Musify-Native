using Musify.Native.Core.ViewModels;

namespace Musify.Native.VisualTests.Support
{
    public sealed class InertViewModelActions : ITrackActions, ICollectionActions
    {
        public bool CanSelectQueueEntry => true;

        public Task PlayAsync(TrackViewModel track, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ToggleLikeAsync(TrackViewModel track, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SelectQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
