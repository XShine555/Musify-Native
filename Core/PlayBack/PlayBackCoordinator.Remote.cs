using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        public async Task StartRemotePlayBackAsync(
            PlayBackContext context,
            PlayBackStart start,
            CancellationToken cancellationToken)
        {
            if (IsPlayingOnAnotherDevice && HasReachableOwner)
            {
                _errors.Report(new UserMessageException(UiText.PlayBackActiveOnAnotherDevice));
                return;
            }

            await RunRemoteOperationAsync(
                new StartPlayBackOperation(context, start, IsShuffle),
                async (snapshot, token) =>
                {
                    if (!_remoteQueue.OwnsPlayBack)
                    {
                        _errors.Report(new UserMessageException(UiText.DeviceDidNotBecomeActive));
                        return;
                    }

                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
                },
                cancellationToken);
        }

        public Task TakeOverPlayBackAsync(CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(
                new TakeOverPlayBackOperation(),
                (snapshot, token) => StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: false, token),
                cancellationToken);

        public Task SelectRemoteQueueEntryAsync(Guid entryId, CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(
                new SelectPlayBackOperation(entryId),
                (snapshot, token) => StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token),
                cancellationToken);

        public Task RemoveQueueEntryAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            if (!track.QueueEntryId.HasValue)
                return Task.CompletedTask;

            var previousEntryId = CurrentRemoteEntryId;

            return RunRemoteOperationAsync(
                new RemovePlayBackOperation(track.QueueEntryId.Value),
                (snapshot, token) => snapshot.State.CurrentEntryId == previousEntryId
                    ? Task.CompletedTask
                    : StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token),
                cancellationToken);
        }

        public Task MoveQueueEntryAsync(QueueEntryMoveRequest request, CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(
                new MovePlayBackOperation(request.EntryId, request.BeforeEntryId),
                cancellationToken);

        public Task MoveQueueEntryNextAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var entryId = track.QueueEntryId;
            var nextEntryId = _queue.Upcoming?.QueueEntryId;
            if (!entryId.HasValue || !nextEntryId.HasValue || nextEntryId == entryId)
                return Task.CompletedTask;

            return MoveQueueEntryAsync(new QueueEntryMoveRequest(entryId.Value, nextEntryId.Value), cancellationToken);
        }

        public Task MoveQueueEntryToEndAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            track.QueueEntryId.HasValue
                ? RunRemoteOperationAsync(new MoveToEndPlayBackOperation(track.QueueEntryId.Value), cancellationToken)
                : Task.CompletedTask;

        public Task ClearUpcomingQueueAsync(CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(new ClearPlayBackOperation(), cancellationToken);

        public Task InsertTrackAsync(
            TrackViewModel track,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken) =>
            track.CanPlay
                ? RunRemoteOperationAsync(
                    new InsertPlayBackOperation(new TrackPlayBackContext(track.Id), placement),
                    cancellationToken)
                : Task.CompletedTask;

        public Task InsertCollectionAsync(
            CollectionViewModel collection,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken)
        {
            var context = collection.ToPlayBackContext();

            return context == null
                ? Task.CompletedTask
                : RunRemoteOperationAsync(new InsertPlayBackOperation(context, placement), cancellationToken);
        }

        public void StartRemotePolling(CancellationToken cancellationToken)
        {
            if (_remoteQueue.IsRemoteSession)
                _remotePolling.Start(cancellationToken);
        }

        Guid? CurrentRemoteEntryId => _remoteQueue.Snapshot?.State.CurrentEntryId;

        Guid? ActiveDeviceId => _remoteQueue.Snapshot?.State.ActiveDeviceId;

        bool HasReachableOwner
        {
            get
            {
                var activeDeviceId = ActiveDeviceId;

                return activeDeviceId.HasValue
                    && (activeDeviceId == _remoteQueue.DeviceId || !Devices.IsKnownOffline(activeDeviceId.Value));
            }
        }

        Task RunRemoteOperationAsync(PlayBackOperation operation, CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(operation, (_, _) => Task.CompletedTask, cancellationToken);

        async Task RunRemoteOperationAsync(
            PlayBackOperation operation,
            Func<PlayBackSnapshot, CancellationToken, Task> onApplied,
            CancellationToken cancellationToken)
        {
            if (!UsesRemoteQueue)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(operation, token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);
                await onApplied(snapshot, token);
            }, cancellationToken);
        }

        async Task<bool> ExecuteRemoteOperationAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            if (await _remoteQueue.ExecuteAsync(operation, cancellationToken))
                return true;

            _errors.Report(new UserMessageException(UiText.RemoteQueueChanged));

            return false;
        }

        void SyncRemoteOperation(PlayBackOperation operation, string description) =>
            _background.Run(token => ExecuteRemoteOperationAsync(operation, token), description);

        async Task StartRemoteSnapshotCurrentAsync(
            PlayBackSnapshot snapshot,
            bool startAtBeginning,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.OwnsPlayBack)
                return;

            var entryId = snapshot.State.CurrentEntryId;
            if (!entryId.HasValue)
            {
                _preparedPlayBackEntryId = null;
                StopAndInterruptListening();
                return;
            }

            var track = _queue.Find(entryId.Value);
            if (track == null)
                return;

            if (!snapshot.State.IsPlaying)
            {
                ShowPausedTrack(track, snapshot.State.PositionSeconds);
                return;
            }

            await StartTrackAsync(track, startAtBeginning ? 0 : snapshot.State.PositionSeconds, cancellationToken);
        }

        void ShowPausedTrack(TrackViewModel track, double positionSeconds)
        {
            _preparedPlayBackEntryId = null;
            StopPlayBack();

            IsPlaying = false;
            DurationSeconds = track.Track.Duration;
            ShowPosition(Math.Clamp(positionSeconds, 0, DurationSeconds));
        }
    }
}
