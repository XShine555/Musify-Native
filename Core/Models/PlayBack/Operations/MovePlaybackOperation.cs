namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record MovePlaybackOperation(Guid EntryId, Guid BeforeEntryId) : PlaybackOperation;
}
