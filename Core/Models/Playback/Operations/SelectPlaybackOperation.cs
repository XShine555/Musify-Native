namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record SelectPlaybackOperation(Guid EntryId) : PlaybackOperation;
}
