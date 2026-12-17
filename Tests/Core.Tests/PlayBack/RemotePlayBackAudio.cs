using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.PlayBack
{
    sealed class RemotePlayBackAudio : IMediaPlayBack
    {
        public int PlayCalls { get; private set; }

        public int StopCalls { get; private set; }

        public int SeekCalls { get; private set; }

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

        public Task PlayAsync(Uri uri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            PlayCalls++;
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: true, 0, 123, Error: null));
            return Task.CompletedTask;
        }

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Pause() => StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 12, 123, Error: null));

        public void Resume() => StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: true, 12, 123, Error: null));

        public void Stop()
        {
            StopCalls++;
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, Error: null));
        }

        public void Seek(double positionSeconds) => SeekCalls++;

        public void SetVolume(double volume)
        {
        }

        public void Dispose()
        {
        }
    }
}
