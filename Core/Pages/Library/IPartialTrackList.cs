using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public interface IPartialTrackList
    {
        bool IsPartial { get; }

        bool Contains(TrackViewModel track);
    }
}
