namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
}
