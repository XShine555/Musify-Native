using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestPlayback : IMediaPlayback
    {
        public int PlayCalls { get; private set; }

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended { add { } remove { } }

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            PlayCalls++;
            StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: true, 0, 123, Error: null));

            return Task.CompletedTask;
        }

        public void Stop() => StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: false, 0, 0, Error: null));

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Pause() => StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: false, 1, 123, Error: null));

        public void Resume() => StateChanged?.Invoke(new MediaPlaybackState(IsPlaying: true, 1, 123, Error: null));

        public void Seek(double positionSeconds)
        {
        }

        public void SetVolume(double volume)
        {
        }

        public void Dispose()
        {
        }
    }
}
