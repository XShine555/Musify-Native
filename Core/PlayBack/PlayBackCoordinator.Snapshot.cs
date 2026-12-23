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
                _start.Cancel();
                _preparedPlayBackEntryId = null;
                StopPlayBack();
                IsPlaying = false;
                CurrentTrack = null;

                ForgetQueueContext();
                _queue.Clear();
                _remoteSnapshots.Reset();
                _seeks.Reset();
                _remoteClock.Stop();
                Devices.ShowDevices([], activeDeviceId: null);

                NotifyOwnershipChanged();
            });
        }

        async Task CheckpointRemotePlayBackAsync(
            Guid entryId,
            MediaPlayBackState state,
            CancellationToken cancellationToken)
        {
            var generation = _session.Generation;

            try
            {
                await _remoteQueue.CheckpointAsync(
                    entryId,
                    state.PositionSeconds,
                    state.IsPlaying,
                    cancellationToken);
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

        List<TrackViewModel> BuildQueueTracks(PlayBackSnapshot snapshot)
        {
            var tracks = snapshot.Tracks.DistinctBy(track => track.Id).ToDictionary(track => track.Id);
            var previousRows = Queue
                .Where(row => row.QueueEntryId.HasValue)
                .DistinctBy(row => row.QueueEntryId)
                .ToDictionary(row => row.QueueEntryId.GetValueOrDefault());

            var rows = new List<TrackViewModel>(snapshot.State.Items.Count);
            foreach (var entry in snapshot.State.Items)
            {
                if (!tracks.TryGetValue(entry.TrackId, out var track))
                    continue;

                var isKept = previousRows.TryGetValue(entry.Id, out var previous)
                    && IsSameQueueTrack(previous, entry, track);
                rows.Add(isKept && previous != null ? previous : _queueTracks.Create(entry, track, _queueRowActions));
            }

            return rows;
        }

        static bool IsSameQueueTrack(TrackViewModel row, PlayBackQueueEntry entry, PlayBackTrack track) =>
            row.QueueEntryId == entry.Id
            && row.QueueSection == entry.EffectiveSection
            && row.Id == entry.TrackId
            && row.Track.Title == track.Title
            && row.Track.Artist == track.Artist
            && row.Track.Duration == track.DurationSeconds
            && row.Track.OwnerUserId == (track.ArtistUserId ?? string.Empty);

        public void ApplyRemoteSnapshot(PlayBackSnapshot snapshot)
        {
            if (!_remoteQueue.IsRemoteSession || _remoteSnapshots.IsOutdated(snapshot))
                return;

            var change = _remoteSnapshots.Advance(snapshot, _remoteQueue.OwnsPlayBack);
            QueueContext = snapshot.State.Context;
            QueueContextTitle = snapshot.ContextTitle;
            IsAutoplayEnabled = snapshot.State.IsAutoplayEnabled;
            _queue.Show(BuildQueueTracks(snapshot), snapshot.State.CurrentEntryId);
            CurrentTrack = _queue.Current;
            IsShuffle = snapshot.State.Shuffle;
            IsRepeat = IsRepeating(snapshot.State.Repeat);
            ApplyRemotePosition(snapshot, change);
            Devices.ShowActiveDevice(ActiveDeviceId);
            NotifyOwnershipChanged();

            if (_remoteQueue.OwnsPlayBack)
                _remoteClock.Stop();
            else
                FollowOtherDevice(snapshot);
        }

        void ApplyRemotePosition(PlayBackSnapshot snapshot, RemoteSnapshotChange change)
        {
            if (change.IsNewEntry)
                _seeks.Reset();

            var isNewPosition = change.IsNewPosition && !_seeks.TryConsumeOwnEcho(snapshot.State.PositionSeconds);
            DurationSeconds = CurrentTrack?.Track.Duration ?? 0;
            if (CurrentTrack != null && !isNewPosition && _remoteQueue.OwnsPlayBack)
                return;

            var position = Math.Clamp(snapshot.State.PositionSeconds, 0, DurationSeconds);
            var isPrepared = _preparedPlayBackEntryId.HasValue
                && _preparedPlayBackEntryId == snapshot.State.CurrentEntryId;
            if (CurrentTrack != null && isPrepared && _remoteQueue.OwnsPlayBack)
                SeekPlayBack(position);
            else
                ShowPosition(position);
        }

        void ForgetQueueContext()
        {
            QueueContext = null;
            QueueContextTitle = null;
            IsAutoplayEnabled = null;
        }

        void FollowOtherDevice(PlayBackSnapshot snapshot)
        {
            _start.Cancel();
            _preparedPlayBackEntryId = null;
            StopPlayBack();
            IsPlaying = CurrentTrack != null && snapshot.State.IsPlaying;
            SyncRemoteClock(snapshot);
        }

        void NotifyOwnershipChanged()
        {
            OnPropertyChanged(nameof(IsPlayBackOwnedByThisDevice));
            OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
            OnPropertyChanged(nameof(CanSeek));
            NotifyConnectionChanged();
            CommandsChanged?.Invoke();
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
