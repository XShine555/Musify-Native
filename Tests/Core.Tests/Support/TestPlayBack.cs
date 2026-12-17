using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestPlayBack : IMediaPlayBack
    {
        public int PlayCalls { get; private set; }

        public event Action<MediaPlayBackState>? StateChanged;

        public event Action? Ended { add { } remove { } }

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            PlayCalls++;
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: true, 0, 123, Error: null));

            return Task.CompletedTask;
        }

        public void Stop() => StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, Error: null));

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Pause() => StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 1, 123, Error: null));

        public void Resume() => StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: true, 1, 123, Error: null));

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
