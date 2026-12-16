using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.ViewModels
{
    public interface ITrackViewModelFactory
    {
        TrackViewModel CreateTrack(Track track);
    }
}
