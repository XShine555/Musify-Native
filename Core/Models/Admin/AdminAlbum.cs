namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminAlbum(
        Guid Id,
        string Title,
        string? Description,
        int? ReleaseYear,
        string OwnerUserId,
        string OwnerName,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
