using Musify.Native.Core.Playback;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ListPlaybackSources : IPlaybackSourceProvider
    {
        public List<IEnumerable<TrackViewModel>> Lists { get; } = [];

        public IEnumerable<IEnumerable<TrackViewModel>> Sources => Lists;
    }
}
