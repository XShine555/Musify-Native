using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using Native.Core.PlayBack;

namespace Native.Platforms.Desktop
{
    /// <summary>Audio-only LibVLC playback, including the gateway's HLS streams.</summary>
    public sealed class VlcMediaPlayback : IMediaPlayback
    {
        private LibVLC? _library;

        private MediaPlayer? _player;

        private readonly DispatcherTimer _timer;

        private double? _previewDurationSeconds;

        private bool _disposed;

        private double _volume = 1;

        private double? _pendingSeekSeconds;

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended;

        public VlcMediaPlayback()
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) => PublishState();
        }

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();

            if (streamUri.Scheme is not ("http" or "https"))
            {
                throw new ArgumentException("A valid HTTP media URL is required.", nameof(streamUri));
            }

            EnsurePlayer();
            _player!.Stop();
            _pendingSeekSeconds = null;
            _previewDurationSeconds = previewDurationSeconds <= 0 ? null : previewDurationSeconds;

            using var media = new Media(_library!, streamUri);
            media.AddOption(":no-video");
            if (!_player.Play(media))
            {
                throw new InvalidOperationException("The audio stream could not be opened.");
            }

            _player.Volume = (int)(_volume * 100);
            _timer.Start();
            return Task.CompletedTask;
        }

        private void EnsurePlayer()
        {
            if (_player is not null)
            {
                return;
            }

            LibVLCSharp.Shared.Core.Initialize();
            _library = new LibVLC("--no-video", "--quiet");
            _player = new MediaPlayer(_library);
            _player.Playing += (_, _) => Dispatcher.UIThread.Post(() => PublishState());
            _player.Paused += (_, _) => Dispatcher.UIThread.Post(() => PublishState());

            _player.EndReached += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;

                _timer.Stop();
                PublishState();
                Ended?.Invoke();
            });

            _player.EncounteredError += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;

                _timer.Stop();
                StateChanged?.Invoke(new MediaPlaybackState(false, 0, 0, "No se pudo reproducir el audio."));
            });
        }

        public void Pause()
        {
            _player?.SetPause(true);
            PublishState();
        }

        public void Resume()
        {
            _player?.SetPause(false);
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
            _pendingSeekSeconds = null;
            _player?.Stop();
            PublishState();
        }

        public void Seek(double positionSeconds)
        {
            if (_player is null || !double.IsFinite(positionSeconds))
                return;

            var maximum = _previewDurationSeconds ?? (_player.Length > 0 ? _player.Length / 1000d : double.MaxValue);
            _pendingSeekSeconds = Math.Clamp(positionSeconds, 0, maximum);
            PublishState();
        }

        public void SetVolume(double volume)
        {
            if (!double.IsFinite(volume))
                return;

            _volume = Math.Clamp(volume, 0, 1);
            if (_player is not null)
                _player.Volume = (int)(_volume * 100);
        }

        private void PublishState()
        {
            if (_disposed || _player is null)
                return;

            if (_pendingSeekSeconds is double target && _player.IsSeekable && _player.Length > 0)
            {
                var maximum = Math.Min(_player.Length / 1000d, _previewDurationSeconds ?? double.MaxValue);
                _player.Time = (long)(Math.Clamp(target, 0, maximum) * 1000);
                _pendingSeekSeconds = null;
            }

            var positionSeconds = Math.Max(0, _player.Time / 1000d);
            if (_previewDurationSeconds is double preview && positionSeconds >= preview)
            {
                _player.SetPause(true);
                _timer.Stop();
                positionSeconds = preview;
            }

            var durationSeconds = Math.Max(0, _player.Length / 1000d);
            if (_previewDurationSeconds is double limit)
                durationSeconds = Math.Min(durationSeconds, limit);
            StateChanged?.Invoke(new MediaPlaybackState(
                _player.IsPlaying,
                positionSeconds,
                durationSeconds,
                Error: null));
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _timer.Stop();
            _player?.Stop();
            _player?.Dispose();
            _library?.Dispose();
        }
    }
}
