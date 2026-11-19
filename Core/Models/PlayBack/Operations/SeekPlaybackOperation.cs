namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record SeekPlaybackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlaybackOperation;
}
