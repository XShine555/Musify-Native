using Musify.Native.Core.PlayBack;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ListPlayBackSources : IPlayBackSourceProvider
    {
        public List<IEnumerable<TrackViewModel>> Lists { get; } = [];

        public IEnumerable<IEnumerable<TrackViewModel>> Sources => Lists;
    }
}
