using Musify.Native.Core.PlayBack;

namespace Musify.Native.VisualTests.Support
{
    sealed class FixturePlayBack : IMediaPlayBack
    {
        double _position;

        bool _isPlaying;

        public int DisposeCount { get; private set; }

        public event Action<MediaPlayBackState>? StateChanged;

        public event Action? Ended
        {
            add
            {
            }

            remove
            {
            }
        }

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _position = 0;
            _isPlaying = false;
            Publish(166);

            return Task.CompletedTask;
        }

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Pause()
        {
            _isPlaying = false;
            Publish(166);
        }

        public void Resume()
        {
            _isPlaying = true;
            Publish(166);
        }

        public void Stop()
        {
            _isPlaying = false;
            _position = 0;
            Publish(0);
        }

        public void Seek(double positionSeconds)
        {
            _position = Math.Clamp(positionSeconds, 0, 166);
            Publish(166);
        }

        public void SetVolume(double volume)
        {
        }

        public void Dispose() => DisposeCount++;

        void Publish(double duration) =>
            StateChanged?.Invoke(new MediaPlayBackState(_isPlaying, _position, duration, Error: null));
    }
}
