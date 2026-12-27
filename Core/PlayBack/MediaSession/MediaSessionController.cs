using System.ComponentModel;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.PlayBack.MediaSession
{
    public sealed class MediaSessionController : IDisposable
    {
        const double PositionDriftToleranceSeconds = 2;

        readonly PlayBackCoordinator _playBack;

        readonly NowPlaying _nowPlaying;

        readonly PlayBackQueue _queue;

        readonly IMediaSessionPresenter _presenter;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly TimeProvider _timeProvider;

        MediaSessionState? _published;

        DateTimeOffset _publishedAt;

        bool _isDisposed;

        public MediaSessionController(
            PlayBackCoordinator playBack,
            NowPlaying nowPlaying,
            PlayBackQueue queue,
            IMediaSessionPresenter presenter,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            TimeProvider timeProvider)
        {
            _playBack = playBack;
            _nowPlaying = nowPlaying;
            _queue = queue;
            _presenter = presenter;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _timeProvider = timeProvider;

            _nowPlaying.PropertyChanged += OnNowPlayingPropertyChanged;
            _nowPlaying.CommandsChanged += Refresh;
            _presenter.PlayRequested += OnPlayRequested;
            _presenter.PauseRequested += OnPauseRequested;
            _presenter.NextRequested += OnNextRequested;
            _presenter.PreviousRequested += OnPreviousRequested;
            _presenter.SeekRequested += OnSeekRequested;
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _nowPlaying.PropertyChanged -= OnNowPlayingPropertyChanged;
            _nowPlaying.CommandsChanged -= Refresh;
            _presenter.PlayRequested -= OnPlayRequested;
            _presenter.PauseRequested -= OnPauseRequested;
            _presenter.NextRequested -= OnNextRequested;
            _presenter.PreviousRequested -= OnPreviousRequested;
            _presenter.SeekRequested -= OnSeekRequested;
            Hide();
        }

        void OnNowPlayingPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => Refresh();

        void Refresh()
        {
            var track = _nowPlaying.CurrentTrack;

            if (track == null || !_playBack.IsPlayBackOwnedByThisDevice)
            {
                Hide();

                return;
            }

            var hasQueue = _queue.Tracks.Count > 0;
            var state = new MediaSessionState(
                track.Title,
                track.ArtistName,
                track.Cover?.Large,
                _nowPlaying.DurationSeconds,
                _nowPlaying.PositionSeconds,
                _nowPlaying.IsPlaying,
                _nowPlaying.CanSeek,
                hasQueue,
                hasQueue);

            if (_published != null && !NeedsUpdate(_published, state))
                return;

            _presenter.Show(state);
            _published = state;
            _publishedAt = _timeProvider.GetUtcNow();
        }

        void Hide()
        {
            if (_published == null)
                return;

            _published = null;
            _presenter.Hide();
        }

        bool NeedsUpdate(MediaSessionState published, MediaSessionState current)
        {
            if (published with { PositionSeconds = 0 } != current with { PositionSeconds = 0 })
                return true;

            var elapsedSeconds = published.IsPlaying ? (_timeProvider.GetUtcNow() - _publishedAt).TotalSeconds : 0;
            var expectedPosition = published.PositionSeconds + elapsedSeconds;

            return Math.Abs(current.PositionSeconds - expectedPosition) > PositionDriftToleranceSeconds;
        }

        void OnPlayRequested() => Route(() => !_nowPlaying.IsPlaying && CanToggle, _playBack.TogglePlayBackAsync, "Play");

        void OnPauseRequested() => Route(() => _nowPlaying.IsPlaying && CanToggle, _playBack.TogglePlayBackAsync, "Pause");

        void OnNextRequested() => Route(() => CanSkip, _playBack.PlayNextAsync, "Next track");

        void OnPreviousRequested() => Route(() => CanSkip, _playBack.PlayPreviousAsync, "Previous track");

        void OnSeekRequested(double positionSeconds) => Route(
            () => _nowPlaying.CanSeek,
            cancellationToken => _playBack.SeekAsync(positionSeconds, cancellationToken),
            "Seek");

        bool CanToggle => _nowPlaying.CurrentTrack != null;

        bool CanSkip => _queue.Tracks.Count > 0;

        void Route(Func<bool> isAllowed, Func<CancellationToken, Task> command, string description)
        {
            _uiDispatcher.Post(() =>
            {
                if (_isDisposed || !_playBack.IsPlayBackOwnedByThisDevice || !isAllowed())
                    return;

                _background.Run(command, "Media session command: " + description);
            });
        }
    }
}
