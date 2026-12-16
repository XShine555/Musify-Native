namespace Musify.Native.Core.Models.Playback.Contexts
{
    public sealed record SelectionPlaybackContext(IReadOnlyList<Guid> TrackIds) : PlaybackContext;
}
