using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Progress;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class RemoteQueueMirror
    {
        readonly IRemoteQueue _remoteQueue;

        readonly TrackPlayer _player;

        readonly NowPlaying _nowPlaying;

        readonly PlayBackQueue _queue;

        readonly QueueRowBuilder _rows;

        readonly SessionState _session;

        readonly IUiDispatcher _uiDispatcher;

        readonly RemotePlayBackClock _clock;

        readonly RemoteSnapshotTracker _snapshots = new RemoteSnapshotTracker();

        readonly OwnSeekEchoes _ownSeeks = new OwnSeekEchoes();

        public RemoteQueueMirror(
            IRemoteQueue remoteQueue,
            TrackPlayer player,
            NowPlaying nowPlaying,
            PlayBackQueue queue,
            QueueRowBuilder rows,
            SessionState session,
            IUiDispatcher uiDispatcher,
            TimeProvider timeProvider)
        {
            _remoteQueue = remoteQueue;
            _player = player;
            _nowPlaying = nowPlaying;
            _queue = queue;
            _rows = rows;
            _session = session;
            _uiDispatcher = uiDispatcher;
            _clock = new RemotePlayBackClock(timeProvider);

            _clock.Elapsed += OnClockElapsed;
        }

        public bool TryShow(PlayBackSnapshot snapshot)
        {
            if (_snapshots.IsOutdated(snapshot))
                return false;

            var change = _snapshots.Advance(snapshot, _remoteQueue.OwnsPlayBack);
            _queue.ShowSnapshot(_rows.Build(snapshot, _queue.Tracks), snapshot);
            _nowPlaying.CurrentTrack = _queue.Current;
            _queue.ShowSettings(snapshot.State);
            ShowSnapshotPosition(snapshot, change);

            if (_remoteQueue.OwnsPlayBack)
                _clock.Stop();
            else
                FollowOtherDevice(snapshot.State);

            return true;
        }

        public void Seek(double positionSeconds)
        {
            if (_remoteQueue.OwnsPlayBack)
            {
                _ownSeeks.Remember(positionSeconds);
                _player.Seek(positionSeconds);
                return;
            }

            _nowPlaying.ShowPosition(positionSeconds);
            _clock.MoveTo(positionSeconds);
        }

        public void StopClock() => _clock.Stop();

        public void Reset()
        {
            _snapshots.Reset();
            _ownSeeks.Clear();
            _clock.Stop();
        }

        void ShowSnapshotPosition(PlayBackSnapshot snapshot, RemoteSnapshotChange change)
        {
            if (change.IsNewEntry)
            {
                _ownSeeks.Clear();
                _player.ForgetPendingSeek();
            }

            var isNewPosition = change.IsNewPosition && !_ownSeeks.TryConsume(snapshot.State.PositionSeconds);
            _nowPlaying.DurationSeconds = _nowPlaying.CurrentTrack?.Track.Duration ?? 0;
            if (_nowPlaying.HasCurrentTrack && !isNewPosition && _remoteQueue.OwnsPlayBack)
                return;

            var position = Math.Clamp(snapshot.State.PositionSeconds, 0, _nowPlaying.DurationSeconds);
            var isPrepared = _player.IsPrepared(snapshot.State.CurrentEntryId);
            if (_nowPlaying.HasCurrentTrack && isPrepared && _remoteQueue.OwnsPlayBack)
                _player.Seek(position);
            else
                _nowPlaying.ShowPosition(position);
        }

        void FollowOtherDevice(PlayBackState state)
        {
            _player.Discard();
            _nowPlaying.IsPlaying = _nowPlaying.HasCurrentTrack && state.IsPlaying;

            if (_nowPlaying.IsPlaying)
                _clock.Start(_nowPlaying.PositionSeconds);
            else
                _clock.Stop();
        }

        void OnClockElapsed()
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation)
                    AdvanceClock();
            });
        }

        void AdvanceClock()
        {
            if (!_clock.IsRunning || _remoteQueue.OwnsPlayBack)
                return;

            var position = Math.Clamp(_clock.PositionSeconds, 0, _nowPlaying.DurationSeconds);
            _nowPlaying.ShowPosition(position);

            if (position >= _nowPlaying.DurationSeconds)
                _clock.Stop();
        }
    }
}
