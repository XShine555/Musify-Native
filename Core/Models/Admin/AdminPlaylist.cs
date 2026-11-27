using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminPlaylist(
        Guid Id,
        string Name,
        string? Description,
        string OwnerUserId,
        string OwnerName,
        PlaylistVisibility Visibility,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthor> CoAuthors);
}
