using System;
using System.Threading;
using System.Threading.Tasks;

namespace Native.Playback;

public sealed record MediaPlaybackState(bool IsPlaying, double PositionSeconds, double DurationSeconds, string? Error = null);

public interface IMediaPlayback : IDisposable
{
    event Action<MediaPlaybackState>? StateChanged;
    event Action? Ended;
    Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default);
    void Pause();
    void Resume();
    void Stop();
    void Seek(double positionSeconds);
    void SetVolume(double volume);
}
