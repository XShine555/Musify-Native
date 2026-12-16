namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record SetPlayingPlaybackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlaybackOperation;
}
