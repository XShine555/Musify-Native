namespace Native.ViewModels;

public sealed record QueueEntryMoveRequest(Guid EntryId, Guid BeforeEntryId);
