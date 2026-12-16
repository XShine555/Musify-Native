namespace Musify.Native.Core.Models.Playback
{
    public sealed record PlaybackSnapshot(long Version, PlaybackState State, IReadOnlyList<PlaybackTrack> Tracks);
}
