using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlaybackCoordinator
    {
        void OnRemoteSnapshotChanged(PlaybackSnapshot snapshot)
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation != _session.Generation || !IsSignedIn)
                    return;

                ApplyRemoteSnapshot(snapshot);
            });
        }

        void OnRemoteQueueError(Exception exception)
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation)
                    _setError(exception);
            });
        }

        void OnRemoteSessionReset()
        {
            _remoteSessionReset();

            _uiDispatcher.Post(() =>
            {
                CancelCurrentPlayback();
                _preparedPlaybackEntryId = null;
                Interlocked.Increment(ref _playbackRequestId);
                _playback.Stop();
                IsPlaying = false;
                CurrentTrack = null;

                _queue.Clear();
                Queue.Clear();
                _queueIndex = -1;
                _appliedRemoteVersion = -1;
                _lastRemotePositionRevision = -1;
                _lastRemoteEntryId = null;

                ApplyDevices([]);
                OnPropertyChanged(nameof(IsPlaybackOwnedByThisDevice));
                OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
                OnPropertyChanged(nameof(CanSeek));
                CommandsChanged?.Invoke();
            });
        }

        async Task CheckpointRemotePlaybackAsync(
            IRemoteQueue remoteQueue,
            Guid entryId,
            MediaPlaybackState state,
            CancellationToken cancellationToken)
        {
            var generation = _session.Generation;

            try
            {
                await remoteQueue.CheckpointAsync(
                    entryId,
                    state.PositionSeconds,
                    state.IsPlaying,
                    cancellationToken: cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Remote playback checkpoint failed for queue entry {EntryId}.", entryId);
                _uiDispatcher.Post(() =>
                {
                    if (generation == _session.Generation)
                        _setError(exception);
                });
            }
        }

        public void ApplyRemoteSnapshot(PlaybackSnapshot snapshot)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            if (snapshot.Version <= _appliedRemoteVersion)
                return;

            _appliedRemoteVersion = snapshot.Version;

            var tracks = snapshot.Tracks
                .GroupBy(track => track.Id)
                .ToDictionary(group => group.Key, group => group.First());
            var queueTracks = snapshot.State.Items
                .Where(entry => tracks.ContainsKey(entry.TrackId))
                .Select(entry => _createQueueTrack(entry, tracks[entry.TrackId]))
                .ToList();
            _queue.Clear();
            _queue.AddRange(queueTracks);
            Queue.Replace(queueTracks);
            var currentEntryId = snapshot.State.CurrentEntryId;
            _queueIndex = currentEntryId != null
                ? _queue.FindIndex(item => item.QueueEntryId == currentEntryId)
                : -1;
            CurrentTrack = _queueIndex >= 0 ? _queue[_queueIndex] : null;

            var positionChanged =
                _lastRemoteEntryId != snapshot.State.CurrentEntryId
                || _lastRemotePositionRevision != snapshot.State.PositionRevision;
            _lastRemoteEntryId = snapshot.State.CurrentEntryId;
            _lastRemotePositionRevision = snapshot.State.PositionRevision;

            if (CurrentTrack == null)
            {
                DurationSeconds = 0;
                PositionSeconds = 0;
                _seekPositionSeconds = 0;
                OnPropertyChanged(nameof(SeekPositionSeconds));
            }
            else
            {
                DurationSeconds = CurrentTrack.Track.Duration;
                if (positionChanged)
                {
                    PositionSeconds = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
                    SeekPositionSeconds = PositionSeconds;
                    if (_remoteQueue.OwnsPlayback && _preparedPlaybackEntryId == snapshot.State.CurrentEntryId)
                        _playback.Seek(PositionSeconds);
                }
            }

            IsShuffle = snapshot.State.Shuffle;
            IsRepeat = snapshot.State.Repeat != PlaybackRepeatMode.Off;

            OnPropertyChanged(nameof(IsPlaybackOwnedByThisDevice));
            OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
            OnPropertyChanged(nameof(CanSeek));
            RebuildDeviceList();
            CommandsChanged?.Invoke();

            if (!_remoteQueue.OwnsPlayback)
            {
                CancelCurrentPlayback();
                _preparedPlaybackEntryId = null;
                Interlocked.Increment(ref _playbackRequestId);
                _playback.Stop();
                IsPlaying = false;
            }
        }
    }
}
