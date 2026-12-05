using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlaybackCoordinator
    {
        public async Task StartRemotePlaybackAsync(PlaybackContext context, PlaybackStart start)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            var activeDeviceId = _remoteQueue.Snapshot?.State.ActiveDeviceId;

            if (!_remoteQueue.OwnsPlayback && activeDeviceId != null)
            {
                _setError(
                    new InvalidOperationException(
                        "Playback is active on another device. Take over playback before starting a track here."));
                return;
            }

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new StartPlaybackOperation(context, start, IsShuffle), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (!_remoteQueue.OwnsPlayback)
                {
                    _setError(new InvalidOperationException("This device did not become the active playback device."));
                    return;
                }

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task TakeOverPlaybackAsync()
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new TakeOverPlaybackOperation(), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (_remoteQueue.OwnsPlayback)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: false, token);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task SelectRemoteQueueEntryAsync(Guid entryId)
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new SelectPlaybackOperation(entryId), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task RemoveQueueEntryAsync(TrackViewModel track)
        {
            var entryId = track.QueueEntryId;

            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayback || entryId == null)
                return;

            await RunLoadingAsync(async token =>
            {
                var previousCurrent = _remoteQueue.Snapshot?.State.CurrentEntryId;

                if (!await ExecuteRemoteOperationAsync(new RemovePlaybackOperation(entryId.Value), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (snapshot.State.CurrentEntryId != previousCurrent)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task MoveQueueEntryAsync(QueueEntryMoveRequest request)
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(
                        new MovePlaybackOperation(request.EntryId, request.BeforeEntryId),
                        token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task InsertTracksAsync(IReadOnlyList<TrackViewModel> tracks, PlaybackQueuePlacement placement)
        {
            var trackIds = tracks
                .Where(track => track.CanPlay)
                .Select(track => track.Id)
                .ToArray();
            if (trackIds.Length == 0)
                return;

            PlaybackContext context = trackIds.Length == 1
                ? new TrackPlaybackContext(trackIds[0])
                : new SelectionPlaybackContext(trackIds);

            await InsertRemoteContextAsync(context, placement);
        }

        public async Task InsertCollectionAsync(CollectionViewModel collection, PlaybackQueuePlacement placement)
        {
            if (!TryGetPlaybackContext(collection, out var context))
                return;

            await InsertRemoteContextAsync(context, placement);
        }

        // Mirrors the web "Play next" on a row that is already queued: the entry moves right behind the current one.
        public async Task MoveQueueEntryNextAsync(TrackViewModel track)
        {
            var entryId = track.QueueEntryId;
            if (entryId == null || _queueIndex < 0 || _queueIndex + 1 >= _queue.Count)
                return;

            var nextEntryId = _queue[_queueIndex + 1].QueueEntryId;
            if (nextEntryId == null || nextEntryId == entryId)
                return;

            await MoveQueueEntryAsync(new QueueEntryMoveRequest(entryId.Value, nextEntryId.Value));
        }

        public async Task MoveQueueEntryToEndAsync(TrackViewModel track)
        {
            var entryId = track.QueueEntryId;

            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayback || entryId == null)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new MoveToEndPlaybackOperation(entryId.Value), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        public async Task ClearUpcomingQueueAsync()
        {
            if (!_remoteQueue.IsRemoteSession || !_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new ClearPlaybackOperation(), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken: _background.ApplicationLifetime);
        }

        // An insert does not need ownership: with no session the server makes this device the active one, and with
        // another active device the shared queue changes there, as on the web player.
        async Task InsertRemoteContextAsync(PlaybackContext context, PlaybackQueuePlacement placement)
        {
            if (!_remoteQueue.IsRemoteSession || !IsSignedIn)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new InsertPlaybackOperation(context, placement), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;

                if (snapshot != null)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken: _background.ApplicationLifetime);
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

        internal static bool TryGetPlaybackContext(CollectionViewModel collection, out PlaybackContext context)
        {
            var playlist = collection.Playlist;
            if (playlist != null)
            {
                context = new PlaylistPlaybackContext(playlist.Id);
                return true;
            }

            var album = collection.Album;
            if (album != null)
            {
                context = new AlbumPlaybackContext(album.Id);
                return true;
            }

            var mix = collection.Mix;
            if (mix != null)
            {
                context = new MixPlaybackContext(mix.Id);
                return true;
            }

            context = new SelectionPlaybackContext(
                collection.Tracks
                    .Where(track => track.CanPlay)
                    .Select(track => track.Id)
                    .ToArray());

            return collection.Tracks.Any(track => track.CanPlay);
        }

        async Task StartRemoteSnapshotCurrentAsync(
            PlaybackSnapshot? snapshot,
            bool startAtBeginning,
            CancellationToken cancellationToken)
        {
            if (snapshot == null || snapshot.State.CurrentEntryId == null)
            {
                _preparedPlaybackEntryId = null;
                StopPlayback();
                _listenTracker.Interrupt();
                return;
            }

            var entryId = snapshot.State.CurrentEntryId.Value;

            var track = Queue.FirstOrDefault(item => item.QueueEntryId == entryId);
            if (track == null)
                return;

            if (!snapshot.State.IsPlaying)
            {
                _preparedPlaybackEntryId = null;
                StopPlayback();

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
            PlaybackOperation operation,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
                return false;

            if (await _remoteQueue.ExecuteAsync(operation, cancellationToken))
                return true;

            _setError(new InvalidOperationException("The remote playback queue changed. Refresh it and try again."));
            return false;
        }
    }
}
