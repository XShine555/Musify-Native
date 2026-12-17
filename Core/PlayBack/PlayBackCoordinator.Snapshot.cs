using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        void OnRemoteSnapshotChanged(PlayBackSnapshot snapshot)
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
                    _errors.Report(exception);
            });
        }

        void OnRemoteSessionReset()
        {
            RemoteSessionReset?.Invoke();

            _uiDispatcher.Post(() =>
            {
                CancelCurrentPlayBack();
                _preparedPlayBackEntryId = null;
                Interlocked.Increment(ref _playBackRequestId);
                StopPlayBack();
                IsPlaying = false;
                CurrentTrack = null;

                _queue.Clear();
                Queue.Clear();
                _queueIndex = -1;
                _appliedRemoteVersion = -1;
                _lastRemotePositionRevision = -1;
                _lastRemoteEntryId = null;
                _lastRemoteIsPlaying = false;
                _ownSeekTargets.Clear();

                ApplyDevices([]);
                OnPropertyChanged(nameof(IsPlayBackOwnedByThisDevice));
                OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
                OnPropertyChanged(nameof(CanSeek));
                CommandsChanged?.Invoke();
            });
        }

        async Task CheckpointRemotePlayBackAsync(
            IRemoteQueue remoteQueue,
            Guid entryId,
            MediaPlayBackState state,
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
                        _errors.Report(exception);
                });
            }
        }

        bool ConsumeOwnSeekEcho(double positionSeconds)
        {
            var index = _ownSeekTargets.FindIndex(target => Math.Abs(target - positionSeconds) < SeekEchoToleranceSeconds);
            if (index < 0)
                return false;

            _ownSeekTargets.RemoveRange(0, index + 1);

            return true;
        }

        // Rows are reused by queue entry so a snapshot that only changes the play state leaves the queue list alone.
        List<TrackViewModel> BuildQueueTracks(
            IReadOnlyList<PlayBackQueueEntry> entries,
            Dictionary<Guid, PlayBackTrack> tracks,
            out int reusedCount)
        {
            var previousRows = new Dictionary<Guid, TrackViewModel>();
            foreach (var row in _queue)
            {
                if (row.QueueEntryId.HasValue)
                    previousRows.TryAdd(row.QueueEntryId.Value, row);
            }

            reusedCount = 0;
            var queueTracks = new List<TrackViewModel>(entries.Count);
            foreach (var entry in entries)
            {
                if (!tracks.TryGetValue(entry.TrackId, out var track))
                    continue;

                if (previousRows.TryGetValue(entry.Id, out var previous) && IsSameQueueTrack(previous, entry, track))
                {
                    queueTracks.Add(previous);
                    reusedCount++;
                }
                else
                {
                    queueTracks.Add(_queueTracks.Create(entry, track, _queueRowActions));
                }
            }

            return queueTracks;
        }

        static bool IsSameQueueTrack(TrackViewModel row, PlayBackQueueEntry entry, PlayBackTrack track) =>
            row.QueueEntryId == entry.Id
            && row.Id == entry.TrackId
            && row.Track.Title == track.Title
            && row.Track.Artist == track.Artist
            && row.Track.Duration == track.DurationSeconds
            && row.Track.OwnerUserId == (track.ArtistUserId ?? string.Empty);

        public void ApplyRemoteSnapshot(PlayBackSnapshot snapshot)
        {
            if (!_remoteQueue.IsRemoteSession)
                return;

            if (snapshot.Version <= _appliedRemoteVersion)
                return;

            _appliedRemoteVersion = snapshot.Version;

            var tracks = snapshot.Tracks
                .GroupBy(track => track.Id)
                .ToDictionary(group => group.Key, group => group.First());
            var queueTracks = BuildQueueTracks(snapshot.State.Items, tracks, out var reusedCount);
            _queue.Clear();
            _queue.AddRange(queueTracks);
            if (reusedCount == 0)
                Queue.ReplaceAll(queueTracks);
            else
                Queue.Reconcile(queueTracks);

            var currentEntryId = snapshot.State.CurrentEntryId;
            _queueIndex = currentEntryId != null
                ? _queue.FindIndex(item => item.QueueEntryId == currentEntryId)
                : -1;
            CurrentTrack = _queueIndex >= 0 ? _queue[_queueIndex] : null;

            // Pausing or resuming also bumps the revision, but the server keeps the last checkpoint position, which can
            // be seconds old. The device that plays the audio knows better, so it ignores that position.
            var entryChanged = _lastRemoteEntryId != snapshot.State.CurrentEntryId;
            var isPlayStateChange = !entryChanged && _lastRemoteIsPlaying != snapshot.State.IsPlaying;
            var positionChanged =
                entryChanged
                || (_lastRemotePositionRevision != snapshot.State.PositionRevision
                    && (!isPlayStateChange || !_remoteQueue.OwnsPlayBack));
            _lastRemoteEntryId = snapshot.State.CurrentEntryId;
            _lastRemotePositionRevision = snapshot.State.PositionRevision;
            _lastRemoteIsPlaying = snapshot.State.IsPlaying;

            if (entryChanged)
            {
                _ownSeekTargets.Clear();
                _pendingSeek = null;
            }

            if (positionChanged && ConsumeOwnSeekEcho(snapshot.State.PositionSeconds))
                positionChanged = false;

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
                    var position = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
                    if (_remoteQueue.OwnsPlayBack && _preparedPlayBackEntryId == snapshot.State.CurrentEntryId)
                        SeekPlayBack(position);
                    else
                    {
                        PositionSeconds = position;
                        SeekPositionSeconds = position;
                    }
                }
            }

            IsShuffle = snapshot.State.Shuffle;
            IsRepeat = IsRepeating(snapshot.State.Repeat);

            OnPropertyChanged(nameof(IsPlayBackOwnedByThisDevice));
            OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
            OnPropertyChanged(nameof(CanSeek));
            RebuildDeviceList();
            CommandsChanged?.Invoke();

            if (!_remoteQueue.OwnsPlayBack)
            {
                CancelCurrentPlayBack();
                _preparedPlayBackEntryId = null;
                Interlocked.Increment(ref _playBackRequestId);
                StopPlayBack();
                IsPlaying = false;
            }
        }

        static bool IsRepeating(PlayBackRepeatMode mode) => mode switch
        {
            PlayBackRepeatMode.Off => false,
            PlayBackRepeatMode.Track => true,
            PlayBackRepeatMode.Context => true,
            _ => throw new InvalidDataException("The playback state has an unknown repeat mode.")
        };
    }
}
