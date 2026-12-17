namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminTrackQuery(
        string? Search,
        IReadOnlyList<string> OwnerUserIds,
        string? Genre,
        AdminTrackPublicationStatus? Status,
        int PageNumber,
        int PageSize);
}
