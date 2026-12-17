namespace Musify.Native.Core.PlayBack.MediaSession
{
    // What the system media controls (notification, lock screen, headset) show about this device's playback.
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
