namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlaybackSnapshot(long Version, PlaybackState State, IReadOnlyList<PlaybackTrack> Tracks);
}
