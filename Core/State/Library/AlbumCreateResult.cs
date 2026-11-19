using Musify.Native.Core.Models.Albums;

namespace Musify.Native.Core.State.Library
{
    public sealed record AlbumCreateResult(
        Album? Album,
        bool OutcomeUnknown,
        Exception? Error,
        Exception? RefreshError);
}
