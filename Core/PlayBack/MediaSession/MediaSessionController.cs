using System.ComponentModel;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.PlayBack.MediaSession
{
    // Publishes this device's playback to the system media controls and routes their commands to the coordinator,
    // which applies the same rules as the player buttons (remote ownership, queue and seek limits).
    // Nothing is shown while another device owns playback or when nothing is loaded.
    public sealed class MediaSessionController : IDisposable
    {
        const double PositionDriftToleranceSeconds = 2;

        readonly PlayBackCoordinator _playBack;

        readonly IMediaSessionPresenter _presenter;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly TimeProvider _timeProvider;

        MediaSessionState? _published;

        DateTimeOffset _publishedAt;

        bool _isDisposed;

        public MediaSessionController(
            PlayBackCoordinator playBack,
            IMediaSessionPresenter presenter,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            TimeProvider timeProvider)
        {
            _playBack = playBack;
            _presenter = presenter;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _timeProvider = timeProvider;

            _playBack.PropertyChanged += OnPlayBackPropertyChanged;
            _playBack.CommandsChanged += Refresh;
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
            _playBack.PropertyChanged -= OnPlayBackPropertyChanged;
            _playBack.CommandsChanged -= Refresh;
            _presenter.PlayRequested -= OnPlayRequested;
            _presenter.PauseRequested -= OnPauseRequested;
            _presenter.NextRequested -= OnNextRequested;
            _presenter.PreviousRequested -= OnPreviousRequested;
            _presenter.SeekRequested -= OnSeekRequested;
            Hide();
        }

        void OnPlayBackPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => Refresh();

        void Refresh()
        {
            var track = _playBack.CurrentTrack;

            if (track == null || !_playBack.IsPlayBackOwnedByThisDevice)
            {
                Hide();

                return;
            }

            var hasQueue = _playBack.CanControlPlayBack && _playBack.CurrentQueue.Count > 0;
            var state = new MediaSessionState(
                track.Title,
                track.ArtistName,
                track.Cover?.Medium,
                _playBack.DurationSeconds,
                _playBack.PositionSeconds,
                _playBack.IsPlaying,
                _playBack.CanSeek,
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

        // The system extrapolates the position while playing, so only a jump or another change needs a new state.
        bool NeedsUpdate(MediaSessionState published, MediaSessionState current)
        {
            if (published with { PositionSeconds = 0 } != current with { PositionSeconds = 0 })
                return true;

            var elapsedSeconds = published.IsPlaying ? (_timeProvider.GetUtcNow() - _publishedAt).TotalSeconds : 0;
            var expectedPosition = published.PositionSeconds + elapsedSeconds;

            return Math.Abs(current.PositionSeconds - expectedPosition) > PositionDriftToleranceSeconds;
        }

        void OnPlayRequested() => Route(() => !_playBack.IsPlaying && CanToggle, _playBack.TogglePlayBackAsync, "Play");

        void OnPauseRequested() => Route(() => _playBack.IsPlaying && CanToggle, _playBack.TogglePlayBackAsync, "Pause");

        void OnNextRequested() => Route(() => CanSkip, _playBack.PlayNextAsync, "Next track");

        void OnPreviousRequested() => Route(() => CanSkip, _playBack.PlayPreviousAsync, "Previous track");

        void OnSeekRequested(double positionSeconds) => Route(
            () => _playBack.CanSeek,
            cancellationToken => _playBack.SeekAsync(positionSeconds, cancellationToken),
            "Seek");

        bool CanToggle => _playBack.CurrentTrack != null && _playBack.CanControlPlayBack;

        bool CanSkip => _playBack.CanControlPlayBack && _playBack.CurrentQueue.Count > 0;

        // Commands arrive on a system thread. The state is checked on the UI thread, where the player runs, and the
        // command then runs as observed background work.
        void Route(Func<bool> isAllowed, Func<CancellationToken, Task> command, string description)
        {
            _uiDispatcher.Post(() =>
            {
                if (_isDisposed || !isAllowed())
                    return;

                _background.Run(command, "Media session command: " + description);
            });
        }
    }
}
