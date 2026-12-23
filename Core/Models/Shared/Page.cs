namespace Musify.Native.Core.Models.Shared
{
    public sealed record Page<T>(
        IReadOnlyList<T> Items,
        int PageNumber,
        int PageSize,
        int PageCount,
        int TotalItemCount,
        bool HasPreviousPage,
        bool HasNextPage)
    {
        public Page<TResult> Map<TResult>(Func<T, TResult> convert) => new Page<TResult>(
            Items.Select(convert).ToArray(),
            PageNumber,
            PageSize,
            PageCount,
            TotalItemCount,
            HasPreviousPage,
            HasNextPage);
    }
}
