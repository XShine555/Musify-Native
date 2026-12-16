using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminOverview(
        int TrackCount,
        [property: JsonPropertyName("playListCount")] int PlaylistCount,
        int AlbumCount,
        IReadOnlyList<AdminActivity> RecentActivity);
}
