namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record NextPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation;
}
