namespace Native.Core.Api.Contracts
{
    internal sealed record AlbumSearchPage(
        IReadOnlyList<AlbumSearchItem> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
