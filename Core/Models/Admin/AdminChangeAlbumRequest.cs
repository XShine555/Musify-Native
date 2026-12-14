namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminChangeAlbumRequest(
        string OwnerUserId,
        string Title,
        string? Description,
        int? ReleaseYear,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
