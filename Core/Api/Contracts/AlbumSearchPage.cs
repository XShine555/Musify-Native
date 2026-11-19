namespace Musify.Native.Core.Api.Contracts
{
    sealed record AlbumSearchPage(
        IReadOnlyList<AlbumSearchItem> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
