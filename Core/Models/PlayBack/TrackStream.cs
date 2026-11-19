namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record TrackStream(
        Uri ManifestUrl,
        string Ticket,
        int ExpiresInSeconds,
        Guid? ListenId,
        int? PreviewDurationSeconds);
}
