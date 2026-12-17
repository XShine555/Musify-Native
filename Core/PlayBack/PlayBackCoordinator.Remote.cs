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
            if (!_remoteQueue.IsRemoteSession)
                return;

            var activeDeviceId = _remoteQueue.Snapshot?.State.ActiveDeviceId;

            if (!_remoteQueue.OwnsPlayBack && activeDeviceId != null)
            {
                _errors.Report(new UserMessageException(UiText.PlayBackActiveOnAnotherDevice));
                return;
            }

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new StartPlayBackOperation(context, start, IsShuffle), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (!_remoteQueue.OwnsPlayBack)
                {
                    _errors.Report(new UserMessageException(UiText.DeviceDidNotBecomeActive));
                    return;
                }

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken);
        }

        public async Task TakeOverPlayBackAsync(CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new TakeOverPlayBackOperation(), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (_remoteQueue.OwnsPlayBack)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: false, token);
            }, cancellationToken);
        }

        public async Task SelectRemoteQueueEntryAsync(Guid entryId, CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayBack)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new SelectPlayBackOperation(entryId), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken);
        }

        public async Task RemoveQueueEntryAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var entryId = track.QueueEntryId;

            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayBack || entryId == null)
                return;

            await _loading.RunAsync(async token =>
            {
                var previousCurrent = _remoteQueue.Snapshot?.State.CurrentEntryId;

                if (!await ExecuteRemoteOperationAsync(new RemovePlayBackOperation(entryId.Value), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (snapshot.State.CurrentEntryId != previousCurrent)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken);
        }

        public async Task MoveQueueEntryAsync(QueueEntryMoveRequest request, CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayBack)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(
                        new MovePlayBackOperation(request.EntryId, request.BeforeEntryId),
                        token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken);
        }

        public async Task InsertTracksAsync(
            IReadOnlyList<TrackViewModel> tracks,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken)
        {
            var trackIds = tracks
                .Where(track => track.CanPlay)
                .Select(track => track.Id)
                .ToArray();
            if (trackIds.Length == 0)
                return;

            PlayBackContext context = trackIds.Length == 1
                ? new TrackPlayBackContext(trackIds[0])
                : new SelectionPlayBackContext(trackIds);

            await InsertRemoteContextAsync(context, placement, cancellationToken);
        }

        public async Task InsertCollectionAsync(
            CollectionViewModel collection,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken)
        {
            if (!TryGetPlayBackContext(collection, out var context))
                return;

            await InsertRemoteContextAsync(context, placement, cancellationToken);
        }

        // Mirrors the web "Play next" on a row that is already queued: the entry moves right behind the current one.
        public async Task MoveQueueEntryNextAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var entryId = track.QueueEntryId;
            if (entryId == null || _queueIndex < 0 || _queueIndex + 1 >= _queue.Count)
                return;

            var nextEntryId = _queue[_queueIndex + 1].QueueEntryId;
            if (nextEntryId == null || nextEntryId == entryId)
                return;

            await MoveQueueEntryAsync(new QueueEntryMoveRequest(entryId.Value, nextEntryId.Value), cancellationToken);
        }

        public async Task MoveQueueEntryToEndAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var entryId = track.QueueEntryId;

            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayBack || entryId == null)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new MoveToEndPlayBackOperation(entryId.Value), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken);
        }

        public async Task ClearUpcomingQueueAsync(CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayBack)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new ClearPlayBackOperation(), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken);
        }

        // An insert does not need ownership: with no session the server makes this device the active one, and with
        // another active device the shared queue changes there, as on the web player.
        async Task InsertRemoteContextAsync(
            PlayBackContext context,
            PlayBackQueuePlacement placement,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession || !IsSignedIn)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new InsertPlayBackOperation(context, placement), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken);
        }

        public void StartRemotePolling(CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            _remotePollingCancellation?.Cancel();
            _remotePollingCancellation?.Dispose();

            _remotePollingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _remotePollingTask = _remoteQueue.StartPollingAsync(TimeSpan.FromSeconds(5), _remotePollingCancellation.Token);
        }

        internal static bool TryGetPlayBackContext(CollectionViewModel collection, out PlayBackContext context)
        {
            var playlist = collection.Playlist;
            if (playlist != null)
            {
                context = new PlaylistPlayBackContext(playlist.Id);
                return true;
            }

            var album = collection.Album;
            if (album != null)
            {
                context = new AlbumPlayBackContext(album.Id);
                return true;
            }

            var mix = collection.Mix;
            if (mix != null)
            {
                context = new MixPlayBackContext(mix.Id);
                return true;
            }

            context = new SelectionPlayBackContext(
                collection.Tracks
                    .Where(track => track.CanPlay)
                    .Select(track => track.Id)
                    .ToArray());

            return collection.Tracks.Any(track => track.CanPlay);
        }

        async Task StartRemoteSnapshotCurrentAsync(
            PlayBackSnapshot? snapshot,
            bool startAtBeginning,
            CancellationToken cancellationToken)
        {
            if (snapshot == null || snapshot.State.CurrentEntryId == null)
            {
                _preparedPlayBackEntryId = null;
                StopAndInterruptListening();
                return;
            }

            var entryId = snapshot.State.CurrentEntryId.Value;

            var track = Queue.FirstOrDefault(item => item.QueueEntryId == entryId);
            if (track == null)
                return;

            if (!snapshot.State.IsPlaying)
            {
                _preparedPlayBackEntryId = null;
                StopPlayBack();

                IsPlaying = false;
                DurationSeconds = track.Track.Duration;
                PositionSeconds = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
                SeekPositionSeconds = PositionSeconds;
                return;
            }

            var position = startAtBeginning ? 0 : snapshot.State.PositionSeconds;

            await StartTrackAsync(track, position, shouldPlay: true, cancellationToken: cancellationToken);
        }

        async Task<bool> ExecuteRemoteOperationAsync(
            PlayBackOperation operation,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return false;

            if (await _remoteQueue.ExecuteAsync(operation, cancellationToken))
                return true;

            _errors.Report(new UserMessageException(UiText.RemoteQueueChanged));
            return false;
        }
    }
}
