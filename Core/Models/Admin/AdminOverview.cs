namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminOverview(
        int TrackCount,
        int PlayListCount,
        int AlbumCount,
        IReadOnlyList<AdminActivity> RecentActivity);
}
