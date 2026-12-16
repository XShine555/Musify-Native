namespace Musify.Native.Core.Models.Playback
{
    public sealed record TrackStream(
        Uri ManifestUrl,
        string Ticket,
        int ExpiresInSeconds,
        Guid? ListenId,
        int? PreviewDurationSeconds);
}
