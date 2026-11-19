namespace Musify.Native.Core.State.Library
{
    sealed record LibraryPlaylistSummaryResult(
        IReadOnlyList<PlaylistSummary> Summaries,
        IReadOnlyList<Exception> Errors);
}
