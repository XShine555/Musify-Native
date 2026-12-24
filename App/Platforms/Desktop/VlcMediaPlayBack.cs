using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Platforms.Desktop
{
    public sealed class VlcMediaPlayBack : IMediaPlayBack
    {
        readonly ILogger<VlcMediaPlayBack> _logger;

        LibVLC? _library;

        MediaPlayer? _player;

        readonly DispatcherTimer _timer;

        sealed record Engine(LibVLC Library, MediaPlayer Player);

        Task<Engine>? _engine;

        double? _previewDurationSeconds;

        bool _disposed;

        double _volume = 1;

        double? _pendingSeekSeconds;

        Task _nativeOperations = Task.CompletedTask;

        bool _isStopRequested;

        int _requestedStreamId;

        int _openedStreamId;

        public event Action<MediaPlayBackState>? StateChanged;

        public event Action? Ended;

        public VlcMediaPlayBack(ILogger<VlcMediaPlayBack> logger)
        {
            _logger = logger;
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
            _isStopRequested = false;
            _previewDurationSeconds = previewDurationSeconds <= 0 ? null : previewDurationSeconds;

            var streamId = ++_requestedStreamId;
            var opening = ChainNativeAsync(() => OpenStream(engine, streamUri, streamId), cancellationToken);
            _nativeOperations = opening;
            var isOpened = await opening;
            if (!isOpened)
            {
                throw new InvalidOperationException("The audio stream could not be opened.");
            }

            if (streamId != _requestedStreamId)
                return;

            engine.Player.Volume = (int)(_volume * 100);
            _timer.Start();
        }

        Task<T> ChainNativeAsync<T>(Func<T> work, CancellationToken cancellationToken)
        {
            var previous = _nativeOperations;

            return Task.Run(
                async () =>
                {
#pragma warning disable VSTHRD003
                    await Task.WhenAny(previous);
#pragma warning restore VSTHRD003

                    return work();
                },
                cancellationToken);
        }

        void StopNative(MediaPlayer? player, LibVLC? library, bool isDisposing)
        {
            if (player == null)
                return;

            _nativeOperations = ChainNativeAsync(
                () =>
                {
                    try
                    {
                        player.Stop();
                        if (isDisposing)
                        {
                            player.Dispose();
                            library?.Dispose();
                        }
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "The audio engine failed to stop.");
                    }

                    return true;
                },
                CancellationToken.None);
        }

        bool OpenStream(Engine engine, Uri streamUri, int streamId)
        {
            engine.Player.Stop();
            Volatile.Write(ref _openedStreamId, streamId);

            using var media = new Media(engine.Library, streamUri);
            media.AddOption(":no-video");

            return engine.Player.Play(media);
        }

        async Task<Engine> GetEngineAsync(CancellationToken cancellationToken)
        {
            _engine ??= Task.Run(CreateEngine);

#pragma warning disable VSTHRD003
            var engine = await _engine.WaitAsync(cancellationToken);
#pragma warning restore VSTHRD003

            _library = engine.Library;
            _player = engine.Player;

            return engine;
        }

        Engine CreateEngine()
        {
            LibVLCSharp.Shared.Core.Initialize();

            var library = OperatingSystem.IsWindows()
                ? new LibVLC("--no-video", "--quiet", "--aout=mmdevice", "--mmdevice-backend=directsound")
                : new LibVLC("--no-video", "--quiet");
            MediaPlayer player;
            try
            {
                player = new MediaPlayer(library);
            }
            catch
            {
                library.Dispose();
                throw;
            }

            player.Playing += (_, _) => Dispatcher.UIThread.Post(() => PublishState());
            player.Paused += (_, _) => Dispatcher.UIThread.Post(() => PublishState());

            player.EndReached += (_, _) => PostForOpenedStream(() =>
            {
                _timer.Stop();
                PublishState();
                Ended?.Invoke();
            });

            player.EncounteredError += (_, _) => PostForOpenedStream(() =>
            {
                _timer.Stop();
                StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, UiText.AudioCouldNotBePlayed));
            });

            return new Engine(library, player);
        }

        void PostForOpenedStream(Action action)
        {
            var streamId = Volatile.Read(ref _openedStreamId);

            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed && streamId == _requestedStreamId)
                    action();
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
            _isStopRequested = true;
            _requestedStreamId++;
            StopNative(_player, _library, isDisposing: false);

            if (!_disposed && _player != null)
                StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, Error: null));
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
            if (_disposed || _player == null || _isStopRequested)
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

            StateChanged?.Invoke(new MediaPlayBackState(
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
            StopNative(_player, _library, isDisposing: true);
        }
    }
}
