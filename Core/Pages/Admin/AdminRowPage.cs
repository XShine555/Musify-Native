namespace Musify.Native.Core.Pages.Admin
{
    public sealed record AdminRowPage<TRow>(IReadOnlyList<TRow> Rows, bool HasNextPage);
}
