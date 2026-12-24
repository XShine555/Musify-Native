using AndroidX.Media3.Common;
using AndroidX.Media3.ExoPlayer;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.PlayBack;
using AndroidApplication = Android.App.Application;
using PlayerState = AndroidX.Media3.Common.BasePlayer.InterfaceConsts;

namespace Musify.Native.Platforms.Android
{
    public sealed class AndroidMediaPlayBack : IMediaPlayBack
    {
        const int NotSuppressed = 0;

        readonly IExoPlayer _player;

        readonly PlaybackListener _listener;

        readonly ILogger<AndroidMediaPlayBack> _logger;

        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

        TaskCompletionSource? _opening;

        double _previewDurationSeconds;

        bool _isReady;

        bool _isDisposed;

        public AndroidMediaPlayBack(ILogger<AndroidMediaPlayBack> logger)
        {
            _logger = logger;
            _player = CreatePlayer();
            _listener = new PlaybackListener(OnStateChanged, PublishState, OnFailed);
            _player.AddListener(_listener);
            _timer.Tick += (_, _) => PublishState();
        }

        public event Action<MediaPlayBackState>? StateChanged;

        public event Action? Ended;

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public async Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            Stop();

            var opening = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _opening = opening;
            _previewDurationSeconds = previewDurationSeconds;

            try
            {
                _player.SetMediaItem(CreateMediaItem(streamUri));
                _player.Prepare();
                await opening.Task.WaitAsync(cancellationToken);
            }
            catch
            {
                if (_opening == opening)
                    Stop();

                throw;
            }

            if (_opening != opening)
                return;

            _isReady = true;
            Resume();
        }

        public void Pause()
        {
            if (_isReady)
                _player.Pause();
        }

        public void Resume()
        {
            if (!_isReady)
                return;

            _player.Play();
            _timer.Start();
        }

        public void Stop()
        {
            _opening?.TrySetCanceled();
            _opening = null;
            _isReady = false;
            _timer.Stop();

            _player.Pause();
            _player.Stop();
            _player.ClearMediaItems();

            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, Error: null));
        }

        public void Seek(double positionSeconds)
        {
            if (!_isReady || !double.IsFinite(positionSeconds))
                return;

            _player.SeekTo(ToMilliseconds(Math.Clamp(positionSeconds, 0, DurationSeconds)));
        }

        public void SetVolume(double volume)
        {
            if (double.IsFinite(volume))
                _player.Volume = (float)Math.Clamp(volume, 0, 1);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Stop();
            _isDisposed = true;
            _player.RemoveListener(_listener);
            _player.Release();
            _listener.Dispose();
        }

        double DurationSeconds
        {
            get
            {
                var durationSeconds = _player.Duration == C.TimeUnset ? 0 : _player.Duration / 1000d;

                return _previewDurationSeconds > 0
                    ? Math.Min(durationSeconds, _previewDurationSeconds)
                    : durationSeconds;
            }
        }

        bool IsPlaying =>
            _player.PlayWhenReady
            && _player.PlaybackSuppressionReason == NotSuppressed
            && (_player.PlaybackState == PlayerState.StateReady || _player.PlaybackState == PlayerState.StateBuffering);

        void OnStateChanged(int playbackState)
        {
            if (playbackState == PlayerState.StateReady && !_isReady)
            {
                _opening?.TrySetResult();
                return;
            }

            PublishState();
            if (playbackState != PlayerState.StateEnded || !_isReady)
                return;

            _timer.Stop();
            Ended?.Invoke();
        }

        void OnFailed(PlaybackException error)
        {
            _logger.LogWarning(error, "The audio stream failed with {ErrorCode}.", error.ErrorCodeName);

            var wasOpening = _opening?.TrySetException(
                new InvalidOperationException("The audio stream could not be opened.", error)) == true;
            if (wasOpening || !_isReady)
                return;

            _isReady = false;
            _timer.Stop();
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, UiText.AudioCouldNotBePlayed));
        }

        void PublishState()
        {
            if (!_isReady)
                return;

            var positionSeconds = Math.Max(0, _player.CurrentPosition / 1000d);
            if (_previewDurationSeconds > 0 && positionSeconds >= _previewDurationSeconds)
            {
                positionSeconds = _previewDurationSeconds;
                _player.Pause();
            }

            if (!IsPlaying)
                _timer.Stop();
            else if (!_timer.IsEnabled)
                _timer.Start();

            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying, positionSeconds, DurationSeconds, Error: null));
        }

        static IExoPlayer CreatePlayer()
        {
            var attributes = new AudioAttributes.Builder()
                .SetUsage(C.UsageMedia)
                ?.SetContentType(C.AudioContentTypeMusic)
                ?.Build();

            return new ExoPlayerBuilder(AndroidApplication.Context)
                .SetAudioAttributes(attributes, true)
                ?.SetHandleAudioBecomingNoisy(true)
                ?.SetWakeMode(C.WakeModeNetwork)
                ?.Build()
                ?? throw new InvalidOperationException("The audio player could not be created.");
        }

        static MediaItem CreateMediaItem(Uri streamUri) =>
            new MediaItem.Builder().SetUri(streamUri.AbsoluteUri)?.Build()
            ?? throw new InvalidOperationException("The audio stream address is not valid.");

        static long ToMilliseconds(double seconds) => (long)(seconds * 1000);
    }
}
