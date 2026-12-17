namespace Musify.Native.Core.Pages.Admin.Lists
{
    public sealed record AdminRowPage<TRow>(IReadOnlyList<TRow> Rows, bool HasNextPage);
}
