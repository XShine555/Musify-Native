using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.State.Library
{
    public sealed record TrackWriteResult(Track Track, Exception? RefreshError);
}
