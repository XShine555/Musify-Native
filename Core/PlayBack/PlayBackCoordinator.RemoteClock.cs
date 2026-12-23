using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        static readonly TimeSpan _remoteClockInterval = TimeSpan.FromSeconds(1);

        ITimer? _remoteClock;

        double _remoteClockBaseSeconds;

        long _remoteClockStartedAt;

        void SyncRemoteClock(PlayBackSnapshot snapshot)
        {
            StopRemoteClock();

            if (CurrentTrack == null || !snapshot.State.IsPlaying)
                return;

            _remoteClockBaseSeconds = PositionSeconds;
            _remoteClockStartedAt = _timeProvider.GetTimestamp();
            _remoteClock = _timeProvider.CreateTimer(
                OnRemoteClockElapsed,
                state: null,
                _remoteClockInterval,
                _remoteClockInterval);
        }

        void StopRemoteClock()
        {
            var clock = _remoteClock;
            _remoteClock = null;
            clock?.Dispose();
        }

        void ShowRemoteSeek(double positionSeconds)
        {
            PositionSeconds = positionSeconds;
            SeekPositionSeconds = positionSeconds;
            _remoteClockBaseSeconds = positionSeconds;
            _remoteClockStartedAt = _timeProvider.GetTimestamp();
        }

        void OnRemoteClockElapsed(object? state)
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation)
                    AdvanceRemoteClock();
            });
        }

        void AdvanceRemoteClock()
        {
            if (_remoteClock == null || _remoteQueue.OwnsPlayBack)
                return;

            var elapsedSeconds = _timeProvider.GetElapsedTime(_remoteClockStartedAt).TotalSeconds;
            var position = Math.Clamp(_remoteClockBaseSeconds + elapsedSeconds, 0, DurationSeconds);
            PositionSeconds = position;
            SeekPositionSeconds = position;

            if (position >= DurationSeconds)
                StopRemoteClock();
        }
    }
}
