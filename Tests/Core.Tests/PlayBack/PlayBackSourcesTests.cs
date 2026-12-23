using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack.Contexts;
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
            var favorites = new List<TrackViewModel> { CreateRow(1) };
            var collection = CreateMix(CreateRow(2));

            sources.Register(PlayBackSourceKind.Favorites, favorites);
            sources.ShowCollection(collection);

            Assert.Equal(new IEnumerable<TrackViewModel>[] { favorites, collection.Tracks }, sources.Sources);
        }

        [Fact]
        public void ClosingTheCollectionRemovesItsList()
        {
            var sources = new PlayBackSources();
            sources.ShowCollection(CreateMix(CreateRow(2)));

            sources.ShowCollection(null);

            Assert.Empty(sources.Sources);
        }

        [Fact]
        public void ATrackOfTheOpenCollectionPlaysTheCollection()
        {
            var sources = new PlayBackSources();
            var row = CreateRow(1);
            var collection = CreateMix(row);
            sources.ShowCollection(collection);

            var context = Assert.IsType<MixPlayBackContext>(sources.FindContext(row));

            Assert.Equal(collection.Mix?.Id, context.Id);
        }

        [Fact]
        public void ATrackPlaysTheContextOfTheListItBelongsTo()
        {
            var sources = new PlayBackSources();
            var favorite = CreateRow(1);
            var found = CreateRow(2);
            var owned = CreateRow(3);
            sources.Register(PlayBackSourceKind.Favorites, [favorite]);
            sources.Register(PlayBackSourceKind.SingleTracks, [found]);
            sources.Register(PlayBackSourceKind.List, [owned]);

            Assert.IsType<FavoritesPlayBackContext>(sources.FindContext(favorite));
            Assert.Equal(new TrackPlayBackContext(found.Id), sources.FindContext(found));
            Assert.Null(sources.FindContext(owned));
            Assert.Null(sources.FindContext(CreateRow(4)));
        }

        static TrackViewModel CreateRow(int number) => CoordinatorHarness.Row(number, TrackAudioStatus.Completed, 10);

        static CollectionViewModel CreateMix(TrackViewModel track)
        {
            var collection = new CollectionViewModel(
                "Mix",
                string.Empty,
                1,
                new InertViewModelActions(),
                mix: new Mix(Guid.NewGuid(), "Mix", Subtitle: null, ItemCount: 1, Items: []),
                playlist: null,
                album: null,
                cover: null,
                artistName: null);
            collection.Tracks.ReplaceAll([track]);

            return collection;
        }
    }
}
