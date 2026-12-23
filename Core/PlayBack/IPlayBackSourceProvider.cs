using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public interface IPlayBackSourceProvider
    {
        IEnumerable<IEnumerable<TrackViewModel>> Sources { get; }

        PlayBackContext? FindContext(TrackViewModel track);
    }
}
