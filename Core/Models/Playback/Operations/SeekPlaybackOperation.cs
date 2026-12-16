namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
}
