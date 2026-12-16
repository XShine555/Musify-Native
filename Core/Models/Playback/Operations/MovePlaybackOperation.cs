namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
}
