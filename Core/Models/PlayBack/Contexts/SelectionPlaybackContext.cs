namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    public sealed record SelectionPlaybackContext(IReadOnlyList<Guid> TrackIds) : PlaybackContext;
}
