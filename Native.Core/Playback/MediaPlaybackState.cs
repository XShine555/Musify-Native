namespace Native.Core.Playback;

public sealed record MediaPlaybackState(
    bool IsPlaying,
    double PositionSeconds,
    double DurationSeconds,
    string? Error = null);
