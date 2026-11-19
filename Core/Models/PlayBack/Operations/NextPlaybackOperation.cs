namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
}
