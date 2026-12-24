using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Music
{
    public sealed class MusicLibraryViewModelTests
    {
        [Fact]
        public async Task GenreOptionsStartWithAllGenresThenSortedDistinctTags()
        {
            await using var host = await CreateHostAsync();

            var options = host.ViewModel.Music.GenreFilter.Options;

            Assert.Equal(new string?[] { null, "Jazz", "Pop", "Rock" }, options.Select(option => option.Value).ToArray());
        }

        [Theory]
        [InlineData(MusicStatusFilter.All, new[] { "Alpha", "Beta", "Gamma", "Delta" })]
        [InlineData(MusicStatusFilter.Processed, new[] { "Alpha" })]
        [InlineData(MusicStatusFilter.Queued, new[] { "Beta" })]
        [InlineData(MusicStatusFilter.Processing, new[] { "Gamma" })]
        [InlineData(MusicStatusFilter.Errors, new[] { "Delta" })]
        public async Task StatusFilterMapsEachApiStatusToItsChoice(MusicStatusFilter filter, string[] expected)
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;

            music.SelectedStatus = filter;
            await music.ReloadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(expected, music.DisplayedTracks.Select(track => track.Title).ToArray());
        }

        [Fact]
        public async Task GenreSearchAndStatusCombineAsAndConditions()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;

            music.SelectedGenre = "Rock";
            await music.ReloadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(new[] { "Alpha", "Gamma" }, music.DisplayedTracks.Select(track => track.Title).ToArray());

            music.SearchText = "gam";
            await music.ReloadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(new[] { "Gamma" }, music.DisplayedTracks.Select(track => track.Title).ToArray());

            music.SelectedStatus = MusicStatusFilter.Processed;
            await music.ReloadAsync(TestContext.Current.CancellationToken);
            Assert.True(music.HasNoMatchingTracks);
            Assert.True(music.HasTracks);
            Assert.Empty(music.DisplayedTracks);
        }

        [Fact]
        public async Task SearchNarrowsTheListToTheMatchingSong()
        {
            await using var host = await CreateHostAsync();

            host.ViewModel.Music.SearchText = "delta";
            await host.ViewModel.Music.ReloadAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Delta", Assert.Single(host.ViewModel.Music.DisplayedTracks).Title);
        }

        [Fact]
        public async Task EmptyLibraryShowsTheMusicHeadingWithoutTheNoMatchState()
        {
            await using var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();

            var music = host.ViewModel.Music;
            Assert.False(music.HasTracks);
            Assert.False(music.HasNoMatchingTracks);
            Assert.Equal("Music", music.HeadingText);
            Assert.Equal("Manage your songs and their details.", music.SubtitleText);
            Assert.Equal("Manage your songs, complete their details and get them ready to play.", music.DescriptionText);
        }

        [Fact]
        public async Task LibraryWithSongsUsesTheUploadedSongsHeading()
        {
            await using var host = await CreateHostAsync();

            Assert.True(host.ViewModel.Music.HasTracks);
            Assert.Equal("Uploaded songs", host.ViewModel.Music.HeadingText);
            Assert.Equal("Manage, edit, and track your songs in one place.", host.ViewModel.Music.SubtitleText);
            Assert.Equal("Manage, edit, and track your songs in one place.", host.ViewModel.Music.DescriptionText);
        }

        [Fact]
        public async Task UnknownStatusFilterIsRejectedAndTheSelectionStays()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;

            Assert.Throws<ArgumentOutOfRangeException>(() => music.SelectedStatus = MusicStatusFilter.Unknown);

            Assert.Equal(MusicStatusFilter.All, music.SelectedStatus);
        }

        [Fact]
        public async Task ResetFiltersClearsSearchGenreAndStatus()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            music.SearchText = "alpha";
            music.SelectedGenre = "Rock";
            music.SelectedStatus = MusicStatusFilter.Errors;

            music.ResetFilters();

            Assert.Equal(string.Empty, music.SearchText);
            Assert.Null(music.SelectedGenre);
            Assert.Equal(MusicStatusFilter.All, music.SelectedStatus);
            Assert.Equal(4, music.DisplayedTracks.Count);
        }

        [Fact]
        public async Task SelectedGenreStaysAppliedWhenTheServerReturnsNoMatches()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            music.SelectedGenre = "Jazz";
            host.Server.OwnedTracks.RemoveAll(track => track.Tags.Contains("Jazz"));

            await music.ReloadAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Jazz", music.SelectedGenre);
            Assert.True(music.HasNoMatchingTracks);
            Assert.Empty(music.DisplayedTracks);
        }

        [Fact]
        public async Task OpeningMusicLoadsOnePageAndScrollingAppendsWithoutReplacingRows()
        {
            var server = new LibraryServer();
            for (var index = 1; index <= 55; index++)
                server.OwnedTracks.Add(LibrarySeed.Track(index, $"Song {index}", TrackAudioStatus.Completed));

            await using var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            var token = TestContext.Current.CancellationToken;
            await host.InitializeAsync();
            Assert.Equal(50, host.ViewModel.Library.MyTracks.Count);

            var music = host.ViewModel.Music;
            await music.ReloadAsync(token);
            Assert.Equal(50, music.DisplayedTracks.Count);
            var first = music.DisplayedTracks[0];

            await music.LoadNextPageAsync(token);
            Assert.Equal(55, music.DisplayedTracks.Count);
            Assert.Same(first, music.DisplayedTracks[0]);
            Assert.Equal("Song 55", music.DisplayedTracks[^1].Title);
            host.ViewModel.Library.Editor.OpenTrackEditor(music.DisplayedTracks[^1]);

            var requests = server.Requests.Count;
            await music.LoadNextPageAsync(token);
            Assert.Equal(requests, server.Requests.Count);

            await host.ViewModel.Library.LoadAllOwnedTracksAsync(token);
            Assert.Equal(55, host.ViewModel.Library.MyTracks.Count);
        }

        [Fact]
        public async Task FailedPageCanBeRetriedWithoutDiscardingTheFirstPage()
        {
            var server = new LibraryServer();
            for (var index = 1; index <= 51; index++)
                server.OwnedTracks.Add(LibrarySeed.Track(index, $"Song {index}", TrackAudioStatus.Completed));

            server.Intercept = request => request.RequestUri?.Query.Contains("pageNumber=2", StringComparison.Ordinal) == true
                ? TestResponses.Empty(System.Net.HttpStatusCode.ServiceUnavailable)
                : null;
            await using var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            var music = host.ViewModel.Music;
            var token = TestContext.Current.CancellationToken;
            await music.ReloadAsync(token);
            var first = music.DisplayedTracks[0];

            await music.LoadNextPageAsync(token);
            Assert.True(music.HasLoadError);
            Assert.Equal(50, music.DisplayedTracks.Count);

            server.Intercept = null;
            await music.RetryCommand.ExecuteAsync(null);
            Assert.False(music.HasLoadError);
            Assert.Equal(51, music.DisplayedTracks.Count);
            Assert.Same(first, music.DisplayedTracks[0]);

            music.SearchText = "Song 51";
            await music.ReloadAsync(token);
            Assert.Equal("Song 51", Assert.Single(music.DisplayedTracks).Title);
        }

        [Fact]
        public async Task LocalPlayBackCanQueueSongsBeyondTheDisplayedPage()
        {
            var server = new LibraryServer();
            for (var index = 1; index <= 51; index++)
                server.OwnedTracks.Add(LibrarySeed.Track(index, $"Song {index}", TrackAudioStatus.Completed));

            await using var host = new ViewModelHost(
                server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            var music = host.ViewModel.Music;
            await music.ReloadAsync(TestContext.Current.CancellationToken);

            await music.DisplayedTracks[0].PlayCommand.ExecuteAsync(null);

            Assert.Equal(50, music.DisplayedTracks.Count);
            Assert.Contains(host.ViewModel.Queue.Items, item => item.Track.Id == server.OwnedTracks[^1].Id);
        }

        [Fact]
        public async Task RequestDeleteOpensTheConfirmationForTheSong()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;

            music.RequestDelete(host.ViewModel.Library.MyTracks[0]);

            Assert.True(music.IsDeleteConfirmationOpen);
            Assert.Equal("Delete ‘Alpha’ permanently?", music.DeleteConfirmationMessage);
        }

        [Fact]
        public async Task DismissingClosesTheDeleteConfirmation()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            music.RequestDelete(host.ViewModel.Library.MyTracks[0]);

            Assert.True(music.TryDismiss());

            Assert.False(music.IsDeleteConfirmationOpen);
            Assert.False(music.TryDismiss());
        }

        [Fact]
        public async Task RequestDeleteWithoutASongDoesNothing()
        {
            await using var host = await CreateHostAsync();

            host.ViewModel.Music.RequestDelete(null);

            Assert.False(host.ViewModel.Music.IsDeleteConfirmationOpen);
        }

        [Fact]
        public async Task ConfirmedDeleteRemovesTheSongOnceAndClearsThePendingSong()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            var alpha = host.ViewModel.Library.MyTracks[0];
            music.RequestDelete(alpha);

            await music.ConfirmDeleteAsync(TestContext.Current.CancellationToken);
            await music.ConfirmDeleteAsync(TestContext.Current.CancellationToken);

            var deletes = host.Server.Requests.Count(request => request.Method == HttpMethod.Delete &&
                request.Path == $"/api/tracks/{alpha.Id:D}");
            Assert.Equal(1, deletes);
            Assert.DoesNotContain(host.Server.OwnedTracks, track => track.Id == alpha.Id);
        }

        [Fact]
        public async Task ConfirmWithoutAPendingSongSendsNothing()
        {
            await using var host = await CreateHostAsync();
            var before = host.Server.Requests.Count;

            await host.ViewModel.Music.ConfirmDeleteAsync(TestContext.Current.CancellationToken);

            Assert.Equal(before, host.Server.Requests.Count);
        }

        [Fact]
        public async Task ANewFilterIsPendingUntilItsFirstPageArrives()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.PathGates[$"/api/tracks/users/{LibraryServer.OwnerId}"] = response.Task;

            music.SelectedStatus = MusicStatusFilter.Queued;
            var pending = music.ReloadAsync(TestContext.Current.CancellationToken);
            try
            {
                Assert.True(music.IsPending);
                Assert.True(music.ShowsLibrary);
                Assert.False(music.IsLoadingMore);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(music.IsPending);
        }

        [Fact]
        public async Task ReloadingTheSameQueryKeepsItsRows()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.PathGates[$"/api/tracks/users/{LibraryServer.OwnerId}"] = response.Task;

            var pending = music.ReloadAsync(TestContext.Current.CancellationToken);
            try
            {
                Assert.False(music.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }
        }

        [Fact]
        public async Task LoadingTheNextPageShowsOnlyTheRowsBeingAdded()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            host.Server.OwnedTracks.AddRange(Enumerable.Range(5, 60)
                .Select(id => LibrarySeed.Track(id, $"Song {id}", TrackAudioStatus.Completed, "Pop")));
            await music.ReloadAsync(TestContext.Current.CancellationToken);
            var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.PathGates[$"/api/tracks/users/{LibraryServer.OwnerId}"] = response.Task;

            var pending = music.LoadNextPageAsync(TestContext.Current.CancellationToken);
            try
            {
                Assert.True(music.IsLoadingMore);
                Assert.False(music.IsPending);
            }
            finally
            {
                response.SetResult();
                await pending;
            }

            Assert.False(music.IsLoadingMore);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange([
                LibrarySeed.Track(1, "Alpha", TrackAudioStatus.Completed, "Rock"),
                LibrarySeed.Track(2, "Beta", TrackAudioStatus.Pending, "Jazz"),
                LibrarySeed.Track(3, "Gamma", TrackAudioStatus.Processing, "Rock", "Pop"),
                LibrarySeed.Track(4, "Delta", TrackAudioStatus.Failed),
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            await host.ViewModel.Music.ReloadAsync(TestContext.Current.CancellationToken);
            return host;
        }
    }
}
