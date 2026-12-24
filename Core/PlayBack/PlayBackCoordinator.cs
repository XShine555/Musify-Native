using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed class PlayBackCoordinator : IAsyncDisposable, ILibraryPlayBack
    {
        readonly IMediaPlayBack _engine;

        readonly TrackPlayer _player;

        readonly NowPlaying _nowPlaying;

        readonly PlayBackQueue _queue;

        readonly AnonymousPlayBack _anonymous;

        readonly RemotePlayBack _remote;

        readonly IRemoteQueue _remoteQueue;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        int _disposeStarted;

        public PlayBackCoordinator(
            IMediaPlayBack engine,
            TrackPlayer player,
            NowPlaying nowPlaying,
            PlayBackQueue queue,
            AnonymousPlayBack anonymous,
            RemotePlayBack remote,
            IRemoteQueue remoteQueue,
            SessionState session,
            BackgroundWork background)
        {
            _engine = engine;
            _player = player;
            _nowPlaying = nowPlaying;
            _queue = queue;
            _anonymous = anonymous;
            _remote = remote;
            _remoteQueue = remoteQueue;
            _session = session;
            _background = background;

            _engine.StateChanged += OnEngineStateChanged;
            _engine.Ended += OnEngineEnded;
        }

        public bool IsPlayBackOwnedByThisDevice => Mode.IsPlayBackOwnedByThisDevice;

        IPlayBackMode Mode => _session.IsSignedIn ? _remote : _anonymous;

        public Task PrepareAudioAsync(CancellationToken cancellationToken) =>
            _player.PrepareAudioAsync(cancellationToken);

        public Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken) => track.CanPlay
            ? Mode.PlayTrackAsync(track, cancellationToken)
            : Task.CompletedTask;

        public Task StartRemotePlayBackAsync(
            PlayBackContext context,
            PlayBackStart start,
            CancellationToken cancellationToken) =>
            _remote.StartAsync(context, start, cancellationToken);

        public Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            _remote.SelectEntryAsync(queueEntryId, cancellationToken);

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken)
        {
            if (_nowPlaying.CanSeek && double.IsFinite(positionSeconds))
                Mode.Seek(Math.Clamp(positionSeconds, 0, _nowPlaying.DurationSeconds));

            return Task.CompletedTask;
        }

        public Task TogglePlayBackAsync(CancellationToken cancellationToken) => _nowPlaying.CurrentTrack != null
            ? Mode.TogglePlayBackAsync(_nowPlaying.CurrentTrack, cancellationToken)
            : Task.CompletedTask;

        public Task PlayPreviousAsync(CancellationToken cancellationToken) => _queue.Tracks.Count > 0
            ? Mode.PlayPreviousAsync(cancellationToken)
            : Task.CompletedTask;

        public Task PlayNextAsync(CancellationToken cancellationToken) => _queue.Tracks.Count > 0
            ? Mode.PlayNextAsync(cancellationToken)
            : Task.CompletedTask;

        public void OnIdentityChanged()
        {
            _remote.CancelPolling();
            _player.CancelStart();
        }

        public async Task FinishListeningAsync(CancellationToken cancellationToken)
        {
            await _player.FlushListenProgressAsync(cancellationToken);
            await _player.ResetListenTrackingAsync(cancellationToken);
        }

        public async Task ResetPrivateStateAsync(CancellationToken cancellationToken)
        {
            _remote.StopFollowing();
            await _player.ResetListenTrackingAsync(cancellationToken);

            _player.Discard();
            _nowPlaying.Clear();
            _queue.Clear();
            _nowPlaying.NotifyCommandsChanged();
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return;

            _engine.StateChanged -= OnEngineStateChanged;
            _engine.Ended -= OnEngineEnded;
            _player.CancelStart();
            await _remote.StopAsync();
            _player.Unload();
            try
            {
                await _player.FlushListenProgressAsync(_background.ApplicationLifetime);
            }
            finally
            {
                _player.Dispose();
                await _remoteQueue.DisposeAsync();
            }
        }

        void OnEngineStateChanged(MediaPlayBackState state) => Mode.OnEngineStateChanged(state);

        void OnEngineEnded() => _background.Run(Mode.OnEngineEndedAsync, "Handle playback ended");
    }
}
