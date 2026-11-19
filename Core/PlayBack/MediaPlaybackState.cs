namespace Musify.Native.Core.PlayBack
{
    public sealed record MediaPlaybackState(
        bool IsPlaying,
        double PositionSeconds,
        double DurationSeconds,
        string? Error);
}
