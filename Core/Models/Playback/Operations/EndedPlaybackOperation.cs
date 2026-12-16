namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
}
