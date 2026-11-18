using Native.Core.Models.Albums;

namespace Native.Core.State.Library
{
    public sealed record AlbumCreateResult(
        Album? Album,
        bool OutcomeUnknown,
        Exception? Error,
        Exception? RefreshError);
}
