using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Favorites;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Favorites
{
    public sealed class FavoritesViewModelTests
    {
        [Fact]
        public async Task ShowsEveryLikedSongNumberedInLibraryOrder()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;

            Assert.Equal(
                new[] { "Alpha Song", "Beta Song", "Gamma Tune" },
                favorites.DisplayedTracks.Select(track => track.Title).ToArray());
            Assert.Equal(new[] { 1, 2, 3 }, favorites.DisplayedTracks.Select(track => track.RowNumber).ToArray());
        }

        [Fact]
        public async Task SearchMatchesTitleOrArtistIgnoringCaseAndSurroundingSpaces()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;

            favorites.SearchText = "  ALPHA  ";
            Assert.Equal(new[] { "Alpha Song" }, favorites.DisplayedTracks.Select(track => track.Title).ToArray());

            favorites.SearchText = "artist";
            Assert.Equal(3, favorites.DisplayedTracks.Count);

            favorites.SearchText = "no such song";
            Assert.Empty(favorites.DisplayedTracks);
        }

        [Fact]
        public async Task RowNumbersFollowTheFilteredOrder()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;

            favorites.SearchText = "gamma";

            var only = Assert.Single(favorites.DisplayedTracks);
            Assert.Equal(1, only.RowNumber);
        }

        [Fact]
        public async Task NullSearchTextMeansNoFilter()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;
            favorites.SearchText = "beta";

            favorites.SearchText = null!;

            Assert.Equal(3, favorites.DisplayedTracks.Count);
            Assert.Equal(string.Empty, favorites.SearchText);
        }

        [Fact]
        public async Task ListRefreshesWhenTheLibraryReloadsFavorites()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;
            host.Server.Likes.Add(LibrarySeed.Track(9, "Delta Newly Liked", status: TrackAudioStatus.Completed));

            await host.InitializeAsync();

            Assert.Equal(4, favorites.DisplayedTracks.Count);
            Assert.Equal(4, favorites.DisplayedTracks[3].RowNumber);
        }

        [Fact]
        public async Task DisposedListStopsFollowingLibraryChanges()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;
            favorites.Dispose();
            host.Server.Likes.Add(LibrarySeed.Track(9, "Delta Newly Liked", status: TrackAudioStatus.Completed));

            await host.InitializeAsync();

            Assert.Equal(3, favorites.DisplayedTracks.Count);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.Likes.AddRange([
                LibrarySeed.Track(1, "Alpha Song", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(2, "Beta Song", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(3, "Gamma Tune", status: TrackAudioStatus.Completed),
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playback: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
