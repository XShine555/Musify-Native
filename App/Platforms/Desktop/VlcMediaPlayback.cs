using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using Musify.Native.Core.Localization;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Platforms.Desktop
{
    public sealed class VlcMediaPlayback : IMediaPlayback
    {
        LibVLC? _library;

        MediaPlayer? _player;

        readonly DispatcherTimer _timer;

        sealed record Engine(LibVLC Library, MediaPlayer Player);

        Task<Engine>? _engine;

        double? _previewDurationSeconds;

        bool _disposed;

        double _volume = 1;

        double? _pendingSeekSeconds;

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended;

        public VlcMediaPlayback()
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) => PublishState();
        }

        public async Task PrepareAsync(CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            await GetEngineAsync(cancellationToken);
        }

        public async Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();

            if (streamUri.Scheme != "http" && streamUri.Scheme != "https")
            {
                throw new ArgumentException("A valid HTTP media URL is required.", nameof(streamUri));
            }

            var engine = await GetEngineAsync(cancellationToken);
            ObjectDisposedException.ThrowIf(_disposed, this);

            _pendingSeekSeconds = null;
            _previewDurationSeconds = previewDurationSeconds <= 0 ? null : previewDurationSeconds;

            // Stopping the previous stream and opening a network stream can block, so they stay off the UI thread.
            var isOpened = await Task.Run(() => OpenStream(engine, streamUri), cancellationToken);
            if (!isOpened)
            {
                throw new InvalidOperationException("The audio stream could not be opened.");
            }

            engine.Player.Volume = (int)(_volume * 100);
            _timer.Start();
        }

        static bool OpenStream(Engine engine, Uri streamUri)
        {
            engine.Player.Stop();

            using var media = new Media(engine.Library, streamUri);
            media.AddOption(":no-video");

            return engine.Player.Play(media);
        }

        // Loading libvlc and scanning its plugins is slow, so the engine is created once, off the UI thread, and
        // shared by every caller. It is not tied to one caller's token because the engine outlives a single play.
        async Task<Engine> GetEngineAsync(CancellationToken cancellationToken)
        {
            _engine ??= Task.Run(CreateEngine);

#pragma warning disable VSTHRD003 // reason: _engine is started by this class and is only shared, never owned by a caller
            var engine = await _engine.WaitAsync(cancellationToken);
#pragma warning restore VSTHRD003

            _library = engine.Library;
            _player = engine.Player;

            return engine;
        }

        Engine CreateEngine()
        {
            LibVLCSharp.Shared.Core.Initialize();

            // MMDevice controls session volume while DirectSound avoids the WASAPI buffer wait in libvlc 3.
            var library = OperatingSystem.IsWindows()
                ? new LibVLC("--no-video", "--quiet", "--aout=mmdevice", "--mmdevice-backend=directsound")
                : new LibVLC("--no-video", "--quiet");
            var player = new MediaPlayer(library);
            player.Playing += (_, _) => Dispatcher.UIThread.Post(() => PublishState());
            player.Paused += (_, _) => Dispatcher.UIThread.Post(() => PublishState());

            player.EndReached += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;

                _timer.Stop();
                PublishState();
                Ended?.Invoke();
            });

            player.EncounteredError += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                    return;

                _timer.Stop();
                StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: false, 0, 0, UiText.NoSePudoReproducirElAudio));
            });

            return new Engine(library, player);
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
            if (_player == null || !double.IsFinite(positionSeconds))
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
            if (_player != null)
                _player.Volume = (int)(_volume * 100);
        }

        void PublishState()
        {
            if (_disposed || _player == null)
                return;

            if (_pendingSeekSeconds != null && _player.IsSeekable && _player.Length > 0)
            {
                var maximum = Math.Min(_player.Length / 1000d, _previewDurationSeconds ?? double.MaxValue);
                _player.Time = (long)(Math.Clamp(_pendingSeekSeconds.Value, 0, maximum) * 1000);
                _pendingSeekSeconds = null;
            }

            var positionSeconds = Math.Max(0, _player.Time / 1000d);
            if (_previewDurationSeconds != null && positionSeconds >= _previewDurationSeconds.Value)
            {
                _player.SetPause(true);
                _timer.Stop();
                positionSeconds = _previewDurationSeconds.Value;
            }

            var durationSeconds = Math.Max(0, _player.Length / 1000d);
            if (_previewDurationSeconds != null)
                durationSeconds = Math.Min(durationSeconds, _previewDurationSeconds.Value);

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
