using Android.Media;
using Avalonia.Threading;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Playback;

namespace Musify.Native.Platforms.Android
{
    public sealed class AndroidMediaPlayback : IMediaPlayback
    {
        MediaPlayer? _player;

        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

        double? _previewDurationSeconds;

        double _volume = 1;

        bool _disposed;

        bool _isReady;

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended;

        public AndroidMediaPlayback()
        {
            _timer.Tick += (_, _) => PublishState();
        }

        public async Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            Stop();

            var player = new MediaPlayer();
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
                    StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: false, 0, 0, UiText.AudioCouldNotBePlayed));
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
                player.SetVolume((float)_volume, (float)_volume);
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

            _player.Start();
            _timer.Start();
            PublishState();
        }

        public void Stop()
        {
            _timer.Stop();
            _isReady = false;
            var player = _player;
            _player = null;
            player?.Release();
            player?.Dispose();

            StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: false, 0, 0, Error: null));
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
            if (_isReady)
            {
                _player?.SetVolume((float)_volume, (float)_volume);
            }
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
            StateChanged?.Invoke(new MediaPlaybackState(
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
