using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed class AnonymousPlayBack(TrackPlayer player, NowPlaying nowPlaying, PlayBackQueue queue) : IPlayBackMode
    {
        public bool IsPlayBackOwnedByThisDevice => true;

        public Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            queue.ShowSingle(track);
            nowPlaying.NotifyCommandsChanged();

            return StartFromBeginningAsync(track, cancellationToken);
        }

        public Task TogglePlayBackAsync(TrackViewModel currentTrack, CancellationToken cancellationToken)
        {
            if (!nowPlaying.IsPlaying && nowPlaying.PositionSeconds <= 0)
                return PlayTrackAsync(currentTrack, cancellationToken);

            if (!nowPlaying.IsPlaying && !player.HasPreparedTrack)
                return player.PlayAsync(currentTrack, nowPlaying.PositionSeconds, cancellationToken);

            if (nowPlaying.IsPlaying)
                player.Pause();
            else
                player.Resume();

            return Task.CompletedTask;
        }

        public Task PlayPreviousAsync(CancellationToken cancellationToken) => nowPlaying.CurrentTrack != null
            ? StartFromBeginningAsync(nowPlaying.CurrentTrack, cancellationToken)
            : Task.CompletedTask;

        public Task PlayNextAsync(CancellationToken cancellationToken)
        {
            player.Unload();

            return Task.CompletedTask;
        }

        public void Seek(double positionSeconds) => player.Seek(positionSeconds);

        public void OnEngineStateChanged(MediaPlayBackState state) => player.TryObserve(state);

        public Task OnEngineEndedAsync(CancellationToken cancellationToken)
        {
            player.RequestListenFlush();
            player.Unload();

            return Task.CompletedTask;
        }

        Task StartFromBeginningAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            player.PlayAsync(track, startPositionSeconds: 0, cancellationToken);
    }
}
