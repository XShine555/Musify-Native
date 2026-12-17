namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record MovePlayBackOperation(Guid EntryId, Guid BeforeEntryId) : PlayBackOperation;
}
