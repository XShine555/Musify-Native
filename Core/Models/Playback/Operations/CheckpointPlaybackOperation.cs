namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record CheckpointPlaybackOperation(
        Guid ExpectedEntryId,
        double PositionSeconds,
        bool IsPlaying) : PlaybackOperation;
}
