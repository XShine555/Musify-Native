namespace Musify.Native.Core.PlayBack.MediaSession
{
    public sealed record MediaSessionState(
        string Title,
        string Artist,
        string? CoverAddress,
        double DurationSeconds,
        double PositionSeconds,
        bool IsPlaying,
        bool CanSeek,
        bool CanGoPrevious,
        bool CanGoNext);
}
