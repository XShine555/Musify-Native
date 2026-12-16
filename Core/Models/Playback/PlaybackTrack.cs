namespace Musify.Native.Core.Models.Playback
{
    public sealed record PlaybackTrack(Guid Id, string Title, string Artist, string ArtistUserId, double DurationSeconds);
}
