namespace Musify.Native.Core.Api.Contracts
{
    sealed record TrackSearchPage(
        IReadOnlyList<TrackSearchItem> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
