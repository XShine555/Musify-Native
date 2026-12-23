using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator
    {
        void SyncRemoteClock(PlayBackSnapshot snapshot)
        {
            if (CurrentTrack != null && snapshot.State.IsPlaying)
                _remoteClock.Start(PositionSeconds);
            else
                _remoteClock.Stop();
        }

        void ShowRemoteSeek(double positionSeconds)
        {
            ShowPosition(positionSeconds);
            _remoteClock.MoveTo(positionSeconds);
        }

        void OnRemoteClockElapsed()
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
            if (!_remoteClock.IsRunning || _remoteQueue.OwnsPlayBack)
                return;

            var position = Math.Clamp(_remoteClock.PositionSeconds, 0, DurationSeconds);
            ShowPosition(position);

            if (position >= DurationSeconds)
                _remoteClock.Stop();
        }
    }
}
