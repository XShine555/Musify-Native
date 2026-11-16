namespace Native.Core.State;

internal sealed record LibraryPlaylistSummaryResult(
    IReadOnlyList<PlaylistSummary> Summaries,
    IReadOnlyList<Exception> Errors);
