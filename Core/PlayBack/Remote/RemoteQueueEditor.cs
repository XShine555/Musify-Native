using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class RemoteQueueEditor(RemotePlayBack remote, PlayBackQueue queue)
    {
        public Task RemoveAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            if (!track.QueueEntryId.HasValue)
                return Task.CompletedTask;

            var previousEntryId = remote.CurrentEntryId;

            return remote.RunAsync(
                new RemovePlayBackOperation(track.QueueEntryId.Value),
                (snapshot, token) => snapshot.State.CurrentEntryId == previousEntryId
                    ? Task.CompletedTask
                    : remote.StartCurrentAsync(snapshot, startAtBeginning: true, token),
                cancellationToken);
        }

        public Task MoveAsync(QueueEntryMoveRequest request, CancellationToken cancellationToken) =>
            remote.RunAsync(new MovePlayBackOperation(request.EntryId, request.BeforeEntryId), cancellationToken);

        public Task MoveNextAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var entryId = track.QueueEntryId;
            var nextEntryId = queue.Upcoming?.QueueEntryId;
            if (!entryId.HasValue || !nextEntryId.HasValue || nextEntryId == entryId)
                return Task.CompletedTask;

            return MoveAsync(new QueueEntryMoveRequest(entryId.Value, nextEntryId.Value), cancellationToken);
        }

        public Task MoveToEndAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            track.QueueEntryId.HasValue
                ? remote.RunAsync(new MoveToEndPlayBackOperation(track.QueueEntryId.Value), cancellationToken)
                : Task.CompletedTask;

        public Task ClearUpcomingAsync(CancellationToken cancellationToken) =>
            remote.RunAsync(new ClearPlayBackOperation(), cancellationToken);

        public Task InsertTrackAsync(
            TrackViewModel track,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken) =>
            track.CanPlay
                ? InsertAsync(new TrackPlayBackContext(track.Id), placement, cancellationToken)
                : Task.CompletedTask;

        public Task InsertCollectionAsync(
            CollectionViewModel collection,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken)
        {
            var context = collection.ToPlayBackContext();

            return context == null
                ? Task.CompletedTask
                : InsertAsync(context, placement, cancellationToken);
        }

        Task InsertAsync(
            PlayBackContext context,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken) =>
            remote.RunAsync(new InsertPlayBackOperation(context, placement), cancellationToken);
    }
}
