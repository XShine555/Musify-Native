namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record MoveToEndPlaybackOperation(Guid EntryId) : PlaybackOperation;
}
