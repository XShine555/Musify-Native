using Native.Core.PlayBack;

namespace Native.Core.Tests.Playback;

internal sealed class RemotePlaybackAudio : IMediaPlayback
{
    public int PlayCalls { get; private set; }
    public int StopCalls { get; private set; }
    public int SeekCalls { get; private set; }

    public event Action<MediaPlaybackState>? StateChanged;

    public event Action? Ended { add { } remove { } }

    public Task PlayAsync(Uri uri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default)
    {
        PlayCalls++;
        StateChanged?.Invoke(new(true, 0, 123));
        return Task.CompletedTask;
    }

    public void Pause() => StateChanged?.Invoke(new(false, 12, 123));

    public void Resume() => StateChanged?.Invoke(new(true, 12, 123));

    public void Stop()
    {
        StopCalls++;
        StateChanged?.Invoke(new(false, 0, 0));
    }

    public void Seek(double positionSeconds) => SeekCalls++;

    public void SetVolume(double volume) { }

    public void Dispose() { }
}
