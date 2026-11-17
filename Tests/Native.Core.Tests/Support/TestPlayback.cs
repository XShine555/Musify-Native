using Native.Core.PlayBack;

namespace Native.Core.Tests.Support;

public sealed class TestPlayback : IMediaPlayback
{
    public int PlayCalls { get; private set; }

    public event Action<MediaPlaybackState>? StateChanged;

    public event Action? Ended { add { } remove { } }

    public Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default)
    {
        PlayCalls++;
        StateChanged?.Invoke(new(true, 0, 123));
        return Task.CompletedTask;
    }

    public void Stop() => StateChanged?.Invoke(new(false, 0, 0));

    public void Pause() => StateChanged?.Invoke(new(false, 1, 123));

    public void Resume() => StateChanged?.Invoke(new(true, 1, 123));

    public void Seek(double positionSeconds) { }

    public void SetVolume(double volume) { }

    public void Dispose() { }
}
