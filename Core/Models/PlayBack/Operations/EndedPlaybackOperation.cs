namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record EndedPlaybackOperation(Guid ExpectedEntryId) : PlaybackOperation;
}
