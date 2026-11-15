namespace Native.Models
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
