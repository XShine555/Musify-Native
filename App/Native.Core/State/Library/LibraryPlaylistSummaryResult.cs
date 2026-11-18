namespace Native.Core.State.Library
{
    internal sealed record LibraryPlaylistSummaryResult(
        IReadOnlyList<PlaylistSummary> Summaries,
        IReadOnlyList<Exception> Errors);
}
