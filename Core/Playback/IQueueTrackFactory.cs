using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Playback
{
    public interface IQueueTrackFactory
    {
        TrackViewModel Create(PlaybackQueueEntry entry, PlaybackTrack track, ITrackActions actions);
    }
}
