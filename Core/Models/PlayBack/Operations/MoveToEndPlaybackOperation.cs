namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record MoveToEndPlaybackOperation(Guid EntryId) : PlaybackOperation;
}
