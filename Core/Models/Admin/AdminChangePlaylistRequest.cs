using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminChangePlaylistRequest(
        string OwnerUserId,
        string Name,
        string? Description,
        PlaylistVisibility Visibility,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
