using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public interface IPlayBackSourceProvider
    {
        // The track lists on screen. Playing a row queues the list that holds it.
        IEnumerable<IEnumerable<TrackViewModel>> Sources { get; }
    }
}
