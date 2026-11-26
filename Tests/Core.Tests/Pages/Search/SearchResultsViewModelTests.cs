using System.Collections.Specialized;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Search
{
    public sealed class SearchResultsViewModelTests
    {
        [Fact]
        public async Task AllCategoryShowsTheTopResultThenCappedSongAlbumAndUserSections()
        {
            await using var host = await CreateHostAsync(songs: 10, albums: 4, users: 2);
            var results = host.ViewModel.Results;

            Assert.Equal(SearchCategory.All, results.Category);
            Assert.True(results.IsAllCategory);
            Assert.True(results.TopSectionVisible);
            Assert.Equal(TestData.Track(1, owner: "owner", title: null).Id, results.TopResult?.Id);
            Assert.Equal(8, results.Songs.Count);
            Assert.Equal(3, results.Albums.Count);
            Assert.Equal(2, results.Users.Count);
            Assert.True(results.SongsHeadingVisible);
            Assert.Equal("Search", results.HeaderTitle);
            Assert.Equal("10 songs", results.SongCountText);
            Assert.Equal("4 albums", results.AlbumCountText);
            Assert.Equal("2 users", results.UserCountText);
        }

        [Fact]
        public async Task SongsCategoryListsEverySongWithAQueryHeader()
        {
            await using var host = await CreateHostAsync(songs: 10, albums: 4, users: 2);
            host.ViewModel.SearchText = "tune";
            await host.ViewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            host.ViewModel.Results.SelectCategory(SearchCategory.Songs);

            var results = host.ViewModel.Results;
            Assert.Equal(SearchCategory.Songs, results.Category);
            Assert.False(results.IsAllCategory);
            Assert.False(results.TopSectionVisible);
            Assert.Equal(10, results.Songs.Count);
            Assert.Equal("Songs", results.HeaderTitle);
            Assert.Equal("10 songs found for “tune”", results.HeaderSubtitle);
            Assert.False(results.SongsHeadingVisible);
        }

        [Fact]
        public async Task LoadingAnotherSongsPageOnlyAddsNewCards()
        {
            await using var host = await CreateHostAsync(songs: 52, albums: 0, users: 0);
            var results = host.ViewModel.Results;
            results.SelectCategory(SearchCategory.Songs);
            Assert.Equal(50, results.Songs.Count);

            var changes = new List<NotifyCollectionChangedEventArgs>();
            results.Songs.CollectionChanged += (_, args) => changes.Add(args);
            await host.ViewModel.Search.LoadMoreTracksAsync(TestContext.Current.CancellationToken);

            Assert.Equal(52, results.Songs.Count);
            Assert.Collection(
                changes,
                change => Assert.Equal(50, change.NewStartingIndex),
                change => Assert.Equal(51, change.NewStartingIndex));
            Assert.All(changes, change => Assert.Equal(NotifyCollectionChangedAction.Add, change.Action));
        }

        [Fact]
        public async Task SongsPaginationShowsOnlyTheListLoadingState()
        {
            await using var host = await CreateHostAsync(songs: 52, albums: 0, users: 0);
            var results = host.ViewModel.Results;
            results.SelectCategory(SearchCategory.Songs);
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.TrackSearchGate = response.Task;

            var pending = host.ViewModel.Search.LoadMoreTracksCommand.ExecuteAsync(null);
            try
            {
                Assert.True(results.IsLoadingMore);
                Assert.False(results.IsLoadingInitial);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(results.IsLoadingMore);
            Assert.False(results.IsLoadingInitial);
        }

        [Fact]
        public async Task AlbumAndUserCategoriesShowOnlyTheirOwnList()
        {
            await using var host = await CreateHostAsync(songs: 2, albums: 4, users: 2);
            var results = host.ViewModel.Results;

            results.SelectCategory(SearchCategory.Albums);
            Assert.Equal(4, results.Albums.Count);
            Assert.Empty(results.Songs);
            Assert.False(results.SongsSectionVisible);
            Assert.Equal("Albums", results.HeaderTitle);

            results.SelectCategory(SearchCategory.Users);
            Assert.Equal(2, results.Users.Count);
            Assert.Empty(results.Albums);
            Assert.Equal("2 users found", results.HeaderSubtitle);
        }

        [Fact]
        public async Task CategoryTabsStayVisibleOnlyWhenTheyHaveResults()
        {
            await using var host = await CreateHostAsync(songs: 3, albums: 0, users: 0);
            var results = host.ViewModel.Results;

            Assert.True(results.SongsCategoryVisible);
            Assert.False(results.AlbumsCategoryVisible);
            Assert.False(results.UsersCategoryVisible);
        }

        [Fact]
        public async Task QueryWithNoResultsShowsTheNoResultsState()
        {
            await using var host = await CreateHostAsync(songs: 0, albums: 0, users: 0);
            host.ViewModel.SearchText = "nothing matches";
            await host.ViewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            var results = host.ViewModel.Results;
            Assert.True(results.NoResultsVisible);
            Assert.Equal("No results found", results.NoResultsTitle);
            Assert.Equal("Try a different search or check your spelling.", results.NoResultsDescription);
            Assert.Equal("Results for “nothing matches”", results.HeaderSubtitle);
        }

        [Fact]
        public async Task EmptyQueryNeverShowsTheNoResultsState()
        {
            await using var host = await CreateHostAsync(songs: 0, albums: 0, users: 0);

            Assert.False(host.ViewModel.Results.NoResultsVisible);
            Assert.Equal("Find songs, albums, playlists and users.", host.ViewModel.Results.HeaderSubtitle);
        }

        [Fact]
        public async Task GenreWithoutSongsNamesTheGenreInItsSongsEmptyState()
        {
            await using var host = await CreateHostAsync(songs: 0, albums: 0, users: 0);
            host.ViewModel.Search.SelectedGenre = "Rock";
            await host.ViewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            host.ViewModel.Results.SelectCategory(SearchCategory.Songs);

            var results = host.ViewModel.Results;
            Assert.True(results.NoResultsVisible);
            Assert.Equal("No songs found for Rock", results.NoResultsTitle);
            Assert.Equal("Try another genre or remove the genre filter.", results.NoResultsDescription);
            Assert.Equal("0 songs found in Rock", results.HeaderSubtitle);
        }

        [Fact]
        public async Task SingularCountsAndHeaderFollowTheLatestSearch()
        {
            await using var host = await CreateHostAsync(songs: 1, albums: 0, users: 0);
            var results = host.ViewModel.Results;

            host.ViewModel.SearchText = "fresh";
            await host.ViewModel.Search.SearchAsync(TestContext.Current.CancellationToken);

            Assert.Equal("1 song", results.SongCountText);
            Assert.Equal("0 albums", results.AlbumCountText);
            Assert.Equal("Results for “fresh”", results.HeaderSubtitle);
        }

        static async Task<ViewModelHost> CreateHostAsync(int songs, int albums, int users)
        {
            var server = new LibraryServer();
            for (var index = 1; index <= songs; index++)
                server.SearchTracks.Add(TestData.Track(index, title: $"Tune {index}", owner: "owner"));
            for (var index = 1; index <= albums; index++)
                server.SearchAlbums.Add(TestData.Album(index, owner: "owner"));
            for (var index = 1; index <= users; index++)
                server.SearchUsers.Add(new UserSummary($"user-{index}", $"User {index}", null, null, null, false));

            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playback: null, dispatcher: null);
            await host.InitializeAsync();

            return host;
        }
    }
}
