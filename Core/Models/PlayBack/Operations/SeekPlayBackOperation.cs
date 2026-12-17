namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record SeekPlayBackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlayBackOperation;
}
