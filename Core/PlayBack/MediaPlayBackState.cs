namespace Musify.Native.Core.PlayBack
{
    public sealed record MediaPlayBackState(
        bool IsPlaying,
        double PositionSeconds,
        double DurationSeconds,
        string? Error);
}
