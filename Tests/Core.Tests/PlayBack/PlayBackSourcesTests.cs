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
            Assert.Equal(new TrackPlayBackContext(owned.Id), sources.FindContext(owned));
            var unlisted = CreateRow(4);
            Assert.Equal(new TrackPlayBackContext(unlisted.Id), sources.FindContext(unlisted));
        }

        [Fact]
        public void ATrackOfAListPlaysThePlayableTracksOfThatList()
        {
            var sources = new PlayBackSources();
            var first = CreateRow(1);
            var pending = CoordinatorHarness.Row(2, TrackAudioStatus.Pending, 10);
            var third = CreateRow(3);
            sources.Register(PlayBackSourceKind.List, [first, pending, third]);

            var context = Assert.IsType<SelectionPlayBackContext>(sources.FindContext(third));

            Assert.Equal([first.Id, third.Id], context.TrackIds);
        }

        [Fact]
        public void ATrackOfAClosedCollectionPlaysAlone()
        {
            var sources = new PlayBackSources();
            var row = CreateRow(1);
            sources.ShowCollection(CreateMix(row));

            sources.ShowCollection(null);

            Assert.Equal(new TrackPlayBackContext(row.Id), sources.FindContext(row));
        }

        static TrackViewModel CreateRow(int number) => CoordinatorHarness.Row(number, TrackAudioStatus.Completed, 10);

        static CollectionViewModel CreateMix(TrackViewModel track)
        {
            var collection = new CollectionViewModel(
                "Mix",
                string.Empty,
                1,
                new InertViewModelActions(),
                mix: new Mix(Guid.NewGuid(), MixKind.Unknown, "Mix", Subtitle: null, ItemCount: 1, Items: []),
                playlist: null,
                album: null,
                cover: null,
                artistName: null);
            collection.Tracks.ReplaceAll([track]);

            return collection;
        }
    }
}
