namespace Musify.Native.Core.ViewModels
{
    public sealed record QueueEntryMoveRequest(Guid EntryId, Guid BeforeEntryId);
}
