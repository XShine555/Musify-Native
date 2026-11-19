namespace Musify.Native.Core.Models.Shared
{
    public sealed record Page<T>(
        IReadOnlyList<T> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage);
}
