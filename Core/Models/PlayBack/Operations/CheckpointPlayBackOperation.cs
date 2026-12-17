namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record CheckpointPlayBackOperation(
        Guid ExpectedEntryId,
        double PositionSeconds,
        bool IsPlaying) : PlayBackOperation;
}
