namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record RemovePlaybackOperation(Guid EntryId) : PlaybackOperation;
}
