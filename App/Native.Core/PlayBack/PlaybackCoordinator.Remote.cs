using Native.Core.Models.PlayBack;
using Native.Core.Models.PlayBack.Contexts;
using Native.Core.Models.PlayBack.Operations;
using Native.Core.Models.PlayBack.Starts;
using Native.Core.ViewModels;

namespace Native.Core.PlayBack
{
    public sealed partial class PlaybackCoordinator
    {
        public async Task StartRemotePlaybackAsync(PlaybackContext context, PlaybackStart start)
        {
            if (_remoteQueue is null)
                return;

            var activeDeviceId = _remoteQueue.Snapshot?.State.ActiveDeviceId;
            if (!_remoteQueue.OwnsPlayback && activeDeviceId is not null)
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
                if (snapshot is null)
                    return;

                ApplyRemoteSnapshot(snapshot);
                if (!_remoteQueue.OwnsPlayback)
                {
                    _setError(new InvalidOperationException("This device did not become the active playback device."));
                    return;
                }

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: CancellationToken.None);
        }

        public async Task TakeOverPlaybackAsync()
        {
            if (_remoteQueue is null)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new TakeOverPlaybackOperation(), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot is null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (_remoteQueue.OwnsPlayback)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: false, token);
            }, cancellationToken: CancellationToken.None);
        }

        public async Task SelectRemoteQueueEntryAsync(Guid entryId)
        {
            if (_remoteQueue is null || !_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(new SelectPlaybackOperation(entryId), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot is null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: CancellationToken.None);
        }

        public async Task RemoveQueueEntryAsync(TrackViewModel track)
        {
            if (_remoteQueue is null || !_remoteQueue.OwnsPlayback || track.QueueEntryId is not { } entryId)
                return;

            await RunLoadingAsync(async token =>
            {
                var previousCurrent = _remoteQueue.Snapshot?.State.CurrentEntryId;

                if (!await ExecuteRemoteOperationAsync(new RemovePlaybackOperation(entryId), token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot is null)
                    return;

                ApplyRemoteSnapshot(snapshot);

                if (snapshot.State.CurrentEntryId != previousCurrent)
                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
            }, cancellationToken: CancellationToken.None);
        }

        public async Task MoveQueueEntryAsync(QueueEntryMoveRequest request)
        {
            if (_remoteQueue is null || !_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                if (!await ExecuteRemoteOperationAsync(
                        new MovePlaybackOperation(request.EntryId, request.BeforeEntryId),
                        token))
                    return;

                if (_remoteQueue.Snapshot is { } snapshot)
                    ApplyRemoteSnapshot(snapshot);
            }, cancellationToken: CancellationToken.None);
        }

        public void StartRemotePolling(CancellationToken cancellationToken)
        {
            if (_remoteQueue is null)
                return;

            _remotePollingCancellation?.Cancel();
            _remotePollingCancellation?.Dispose();

            _remotePollingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _remotePollingTask = _remoteQueue.StartPollingAsync(TimeSpan.FromSeconds(5), _remotePollingCancellation.Token);
        }

        internal static bool TryGetPlaybackContext(CollectionViewModel collection, out PlaybackContext context)
        {
            if (collection.Playlist is { } playlist)
            {
                context = new PlaylistPlaybackContext(playlist.Id);
                return true;
            }

            if (collection.Album is { } album)
            {
                context = new AlbumPlaybackContext(album.Id);
                return true;
            }

            if (collection.Mix is { } mix)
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
            if (snapshot?.State.CurrentEntryId is not { } entryId)
            {
                _preparedPlaybackEntryId = null;
                _playback.Stop();
                _listenTracker?.Interrupt();
                return;
            }

            var track = Queue.FirstOrDefault(item => item.QueueEntryId == entryId);
            if (track is null)
                return;

            if (!snapshot.State.IsPlaying)
            {
                _preparedPlaybackEntryId = null;
                _playback.Stop();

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
            if (_remoteQueue is null)
                return false;

            if (await _remoteQueue.ExecuteAsync(operation, cancellationToken))
                return true;

            _setError(new InvalidOperationException("The remote playback queue changed. Refresh it and try again."));
            return false;
        }
    }
}
