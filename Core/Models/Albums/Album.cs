namespace Musify.Native.Core.Models.Albums
{
    public sealed record Album(
        Guid Id,
        string Title,
        string? Description,
        int? ReleaseYear,
        string OwnerUserId,
        int TrackCount,
        string? SmallImageKeyName,
        string? MediumImageKeyName,
        string? LargeImageKeyName,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<Guid> CoverTrackIds);
}
