using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.ViewModels
{
    public sealed record TrackRowOptions(bool IsLiked, CoverSource? Cover, Guid? QueueEntryId)
    {
        public PlayBackQueueSection QueueSection { get; init; }
    }
}
