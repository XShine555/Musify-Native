namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record SetPlayingPlayBackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlayBackOperation;
}
