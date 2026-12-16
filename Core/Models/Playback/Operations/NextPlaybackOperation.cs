namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record NextPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
}
