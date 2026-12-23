using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ListPlayBackSources : IPlayBackSourceProvider
    {
        public List<IEnumerable<TrackViewModel>> Lists { get; } = [];

        public IEnumerable<IEnumerable<TrackViewModel>> Sources => Lists;

        public PlayBackContext? Context { get; set; }

        public PlayBackContext? FindContext(TrackViewModel track) => Context;
    }
}
