using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    public interface IQueueTrackFactory
    {
        TrackViewModel Create(PlayBackQueueEntry entry, PlayBackTrack track, ITrackActions actions);
    }
}
