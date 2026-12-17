namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackTrack(Guid Id, string Title, string Artist, string ArtistUserId, double DurationSeconds);
}
