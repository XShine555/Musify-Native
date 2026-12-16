using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Playback;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackSourcesTests
    {
        [Fact]
        public void RegisteredListsComeBeforeTheOpenCollection()
        {
            var sources = new PlaybackSources();
            var favorites = new List<TrackViewModel> { CoordinatorHarness.Row(1, TrackAudioStatus.Completed, 10) };
            var collection = new List<TrackViewModel> { CoordinatorHarness.Row(2, TrackAudioStatus.Completed, 10) };

            sources.Register(favorites);
            sources.ShowCollection(collection);

            Assert.Equal(new[] { favorites, collection }, sources.Sources);
        }

        [Fact]
        public void ClosingTheCollectionRemovesItsList()
        {
            var sources = new PlaybackSources();
            var collection = new List<TrackViewModel> { CoordinatorHarness.Row(2, TrackAudioStatus.Completed, 10) };
            sources.ShowCollection(collection);

            sources.ShowCollection(null);

            Assert.Empty(sources.Sources);
        }
    }
}
