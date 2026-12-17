namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record EndedPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation;
}
