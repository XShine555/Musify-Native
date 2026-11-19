namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
}
