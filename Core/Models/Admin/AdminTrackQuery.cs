namespace Musify.Native.Core.Models.Admin
{
    // One page of administration tracks. An empty owner list and null filters keep every track.
    public sealed record AdminTrackQuery(
        string? Search,
        IReadOnlyList<string> OwnerUserIds,
        string? Genre,
        AdminTrackPublicationStatus? Status,
        int PageNumber,
        int PageSize);
}
