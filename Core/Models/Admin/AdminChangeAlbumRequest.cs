namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminChangeAlbumRequest(
        string Title,
        string? Description,
        int? ReleaseYear,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
