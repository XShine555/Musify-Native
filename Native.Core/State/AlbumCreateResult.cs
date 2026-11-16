using Native.Core.Models;

namespace Native.Core.State;

public sealed record AlbumCreateResult(
    Album? Album,
    bool OutcomeUnknown,
    Exception? Error,
    Exception? RefreshError);
