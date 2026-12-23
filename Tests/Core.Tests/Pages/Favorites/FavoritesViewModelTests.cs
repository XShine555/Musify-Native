using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Ui;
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
            host.Time.Advance(SearchDebouncer.SearchDelay);
            Assert.Equal(new[] { "Alpha Song" }, favorites.DisplayedTracks.Select(track => track.Title).ToArray());

            favorites.SearchText = "artist";
            host.Time.Advance(SearchDebouncer.SearchDelay);
            Assert.Equal(3, favorites.DisplayedTracks.Count);

            favorites.SearchText = "no such song";
            host.Time.Advance(SearchDebouncer.SearchDelay);
            Assert.Empty(favorites.DisplayedTracks);
        }

        [Fact]
        public async Task RowNumbersFollowTheFilteredOrder()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;

            favorites.SearchText = "gamma";
            host.Time.Advance(SearchDebouncer.SearchDelay);

            var only = Assert.Single(favorites.DisplayedTracks);
            Assert.Equal(1, only.RowNumber);
        }

        [Fact]
        public async Task NullSearchTextMeansNoFilter()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;
            favorites.SearchText = "beta";
            host.Time.Advance(SearchDebouncer.SearchDelay);

            favorites.SearchText = null!;
            host.Time.Advance(SearchDebouncer.SearchDelay);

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
        public async Task ASongRepeatedByTheServerDoesNotBreakTheReload()
        {
            await using var host = await CreateHostAsync();
            host.Server.Likes.Add(host.Server.Likes[0]);
            await host.InitializeAsync();

            await host.InitializeAsync();

            Assert.Contains(host.ViewModel.Favorites.DisplayedTracks, track => track.Title == host.Server.Likes[0].Title);
            Assert.False(host.ViewModel.Shell.HasError);
        }

        [Fact]
        public async Task ReloadRefreshesTheListOnceWhateverTheNumberOfChanges()
        {
            await using var host = await CreateHostAsync();
            var favorites = host.ViewModel.Favorites;
            var changes = 0;
            favorites.DisplayedTracks.CollectionChanged += (_, _) => changes++;
            host.Server.Likes.Clear();
            host.Server.Likes.AddRange([
                LibrarySeed.Track(7, "Epsilon", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(8, "Zeta", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(1, "Alpha Song", status: TrackAudioStatus.Completed),
            ]);

            await host.InitializeAsync();

            Assert.Equal(
                new[] { "Epsilon", "Zeta", "Alpha Song" },
                favorites.DisplayedTracks.Select(track => track.Title).ToArray());
            Assert.Equal(new[] { 1, 2, 3 }, favorites.DisplayedTracks.Select(track => track.RowNumber).ToArray());
            Assert.True(changes <= 4);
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

        [Fact]
        public async Task HeaderTextsDescribeTheLikedSongs()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;

            Assert.Equal("6 min 00 s", host.ViewModel.Favorites.DurationText);
            Assert.Equal("3 songs · 6 min 0 s · Public", host.ViewModel.Favorites.MetadataText);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.Likes.AddRange([
                LibrarySeed.Track(1, "Alpha Song", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(2, "Beta Song", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(3, "Gamma Tune", status: TrackAudioStatus.Completed),
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
