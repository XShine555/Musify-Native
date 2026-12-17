using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackSourcesTests
    {
        [Fact]
        public void RegisteredListsComeBeforeTheOpenCollection()
        {
            var sources = new PlayBackSources();
            var favorites = new List<TrackViewModel> { CoordinatorHarness.Row(1, TrackAudioStatus.Completed, 10) };
            var collection = new List<TrackViewModel> { CoordinatorHarness.Row(2, TrackAudioStatus.Completed, 10) };

            sources.Register(favorites);
            sources.ShowCollection(collection);

            Assert.Equal(new[] { favorites, collection }, sources.Sources);
        }

        [Fact]
        public void ClosingTheCollectionRemovesItsList()
        {
            var sources = new PlayBackSources();
            var collection = new List<TrackViewModel> { CoordinatorHarness.Row(2, TrackAudioStatus.Completed, 10) };
            sources.ShowCollection(collection);

            sources.ShowCollection(null);

            Assert.Empty(sources.Sources);
        }
    }
}
