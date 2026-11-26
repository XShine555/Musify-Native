using Musify.Native.Core.Api;

namespace Musify.Native.Core.ViewModels
{
    public sealed record TrackRowOptions(bool IsLiked, CoverSource? Cover, Guid? QueueEntryId);
}
