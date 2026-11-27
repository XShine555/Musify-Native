namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminCollectionTrack(
        Guid Id,
        string Title,
        string OwnerUserId,
        string OwnerName,
        double Duration);
}
