using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    // A list that may show only some of the owner's tracks, such as a page of a filtered query.
    public interface IPartialTrackList
    {
        bool IsPartial { get; }

        bool Contains(TrackViewModel track);
    }
}
