using System.Runtime.Versioning;
using Android.Content;
using Android.Media;
using Android.OS;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.PlayBack;
using AndroidApplication = Android.App.Application;

namespace Musify.Native.Platforms.Android
{
    public sealed class AndroidMediaPlayBack : IMediaPlayBack
    {
        // Volume while another app announces a short sound (navigation prompt): quieter, not paused.
        const double DuckedVolumeFactor = 0.2;

        MediaPlayer? _player;

        readonly AudioManager _audioManager;

        readonly ILogger<AndroidMediaPlayBack> _logger;

        readonly AudioAttributes _audioAttributes = CreateAudioAttributes();

        readonly AudioFocusListener _focusListener;

        readonly MediaActionReceiver _noisyReceiver;

        AudioFocusRequestClass? _focusRequest;

        bool _hasAudioFocus;

        bool _isNoisyReceiverRegistered;

        bool _resumeWhenFocusReturns;

        bool _isDucked;

        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

        double? _previewDurationSeconds;

        double _volume = 1;

        bool _disposed;

        bool _isReady;

        public event Action<MediaPlayBackState>? StateChanged;

        public event Action? Ended;

        public AndroidMediaPlayBack(ILogger<AndroidMediaPlayBack> logger)
        {
            _logger = logger;
            _audioManager = AndroidApplication.Context.GetSystemService(Context.AudioService) as AudioManager
                ?? throw new InvalidOperationException("The audio service is not available.");
            _focusListener = new AudioFocusListener(focus => Dispatcher.UIThread.Post(() => OnAudioFocusChanged(focus)));
            _noisyReceiver = new MediaActionReceiver(_ => Dispatcher.UIThread.Post(OnBecomingNoisy));
            _timer.Tick += (_, _) => PublishState();
        }

        static AudioAttributes CreateAudioAttributes()
        {
            var builder = new AudioAttributes.Builder();
            builder.SetUsage(AudioUsageKind.Media);
            builder.SetContentType(AudioContentType.Music);

            return builder.Build() ?? throw new InvalidOperationException("The audio attributes could not be built.");
        }

        public async Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            Stop();

            var player = new MediaPlayer();
            player.SetAudioAttributes(_audioAttributes);
            player.SetWakeMode(AndroidApplication.Context, WakeLockFlags.Partial);
            _player = player;
            _previewDurationSeconds = previewDurationSeconds <= 0 ? null : previewDurationSeconds;

            var prepared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            player.Prepared += (_, _) => prepared.TrySetResult();
            player.SeekComplete += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_player == player)
                    PublishState();
            });

            player.Error += (_, args) =>
            {
                args.Handled = true;
                prepared.TrySetException(new InvalidOperationException("The audio stream could not be opened."));
                Dispatcher.UIThread.Post(() =>
                {
                    if (_disposed || _player != player)
                    {
                        return;
                    }

                    _isReady = false;
                    _timer.Stop();
                    StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, UiText.AudioCouldNotBePlayed));
                });
            };

            player.Completion += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_disposed || _player != player)
                {
                    return;
                }

                _timer.Stop();
                PublishState();
                Ended?.Invoke();
            });

            try
            {
                await player.SetDataSourceAsync(streamUri.AbsoluteUri);
                player.PrepareAsync();
                await prepared.Task.WaitAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (_disposed || _player != player)
                {
                    return;
                }

                _isReady = true;
                RequestAudioFocus();
                ApplyVolume();
                player.Start();
                _timer.Start();
                PublishState();
            }
            catch
            {
                if (_player == player)
                {
                    Stop();
                }

                throw;
            }
        }

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Pause()
        {
            if (!_isReady || _player == null)
            {
                return;
            }

            _player.Pause();
            _timer.Stop();
            PublishState();
        }

        public void Resume()
        {
            if (!_isReady || _player == null)
            {
                return;
            }

            _resumeWhenFocusReturns = false;
            RequestAudioFocus();
            ApplyVolume();
            _player.Start();
            _timer.Start();
            PublishState();
        }

        public void Stop()
        {
            _timer.Stop();
            _isReady = false;
            _resumeWhenFocusReturns = false;
            AbandonAudioFocus();
            var player = _player;
            _player = null;
            player?.Release();
            player?.Dispose();

            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, Error: null));
        }

        public void Seek(double positionSeconds)
        {
            if (!_isReady || _player == null || !double.IsFinite(positionSeconds))
            {
                return;
            }

            var maximum = Math.Max(0, _previewDurationSeconds ?? _player.Duration / 1000d);
            _player.SeekTo((int)(Math.Clamp(positionSeconds, 0, maximum) * 1000));
        }

        public void SetVolume(double volume)
        {
            if (!double.IsFinite(volume))
            {
                return;
            }

            _volume = Math.Clamp(volume, 0, 1);
            ApplyVolume();
        }

        void ApplyVolume()
        {
            if (!_isReady || _player == null)
                return;

            var level = (float)(_isDucked ? _volume * DuckedVolumeFactor : _volume);
            _player.SetVolume(level, level);
        }

        void OnAudioFocusChanged(AudioFocus focus)
        {
            if (_disposed || _player == null)
                return;

            switch (focus)
            {
                case AudioFocus.Gain:
                    _isDucked = false;
                    ApplyVolume();

                    if (_resumeWhenFocusReturns)
                    {
                        _resumeWhenFocusReturns = false;
                        Resume();
                    }

                    break;
                case AudioFocus.LossTransientCanDuck:
                    _isDucked = true;
                    ApplyVolume();
                    break;
                case AudioFocus.LossTransient:
                    _resumeWhenFocusReturns = _player.IsPlaying;
                    Pause();
                    break;
                case AudioFocus.Loss:
                    _hasAudioFocus = false;
                    _resumeWhenFocusReturns = false;
                    Pause();
                    break;
            }
        }

        void OnBecomingNoisy()
        {
            if (_disposed || _player == null || !_player.IsPlaying)
                return;

            _logger.LogInformation("Playback paused because the audio output became noisy.");
            Pause();
        }

        void RequestAudioFocus()
        {
            if (!_hasAudioFocus)
            {
                _hasAudioFocus = RequestFocusFromSystem() == AudioFocusRequest.Granted;

                if (!_hasAudioFocus)
                    _logger.LogWarning("Audio focus was not granted; playback continues without it.");
            }

            if (_isNoisyReceiverRegistered)
                return;

            AndroidApplication.Context.RegisterReceiver(_noisyReceiver, new IntentFilter(AudioManager.ActionAudioBecomingNoisy));
            _isNoisyReceiverRegistered = true;
        }

        AudioFocusRequest RequestFocusFromSystem()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                var request = _focusRequest ?? CreateFocusRequest();
                _focusRequest = request;

                return _audioManager.RequestAudioFocus(request);
            }

#pragma warning disable CA1422 // reason: the focus request object exists only from Android 8
            return _audioManager.RequestAudioFocus(_focusListener, global::Android.Media.Stream.Music, AudioFocus.Gain);
#pragma warning restore CA1422
        }

        [SupportedOSPlatform("android26.0")]
        AudioFocusRequestClass CreateFocusRequest()
        {
            var builder = new AudioFocusRequestClass.Builder(AudioFocus.Gain);
            builder.SetAudioAttributes(_audioAttributes);
            builder.SetOnAudioFocusChangeListener(_focusListener);

            return builder.Build() ?? throw new InvalidOperationException("The audio focus request could not be built.");
        }

        void AbandonAudioFocus()
        {
            if (_isNoisyReceiverRegistered)
            {
                AndroidApplication.Context.UnregisterReceiver(_noisyReceiver);
                _isNoisyReceiverRegistered = false;
            }

            if (!_hasAudioFocus)
                return;

            _hasAudioFocus = false;
            _isDucked = false;

            if (OperatingSystem.IsAndroidVersionAtLeast(26) && _focusRequest != null)
            {
                _audioManager.AbandonAudioFocusRequest(_focusRequest);

                return;
            }

#pragma warning disable CA1422 // reason: the focus request object exists only from Android 8
            _audioManager.AbandonAudioFocus(_focusListener);
#pragma warning restore CA1422
        }

        void PublishState()
        {
            if (_disposed || !_isReady || _player == null)
            {
                return;
            }

            var position = Math.Max(0, _player.CurrentPosition / 1000d);
            if (_previewDurationSeconds != null && position >= _previewDurationSeconds.Value)
            {
                _player.Pause();
                _timer.Stop();
                position = _previewDurationSeconds.Value;
            }

            var duration = Math.Max(0, _player.Duration / 1000d);
            StateChanged?.Invoke(new MediaPlayBackState(
                _player.IsPlaying,
                position,
                Math.Min(duration, _previewDurationSeconds ?? double.MaxValue),
                Error: null));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Stop();
        }
    }
}
