using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Music
{
    public sealed class MusicLibraryViewModelTests
    {
        [Fact]
        public async Task GenreOptionsStartWithAllGenresThenSortedDistinctTags()
        {
            await using var host = await CreateHostAsync();

            var options = host.ViewModel.Music.GenreOptions;

            Assert.Equal(new string?[] { null, "Jazz", "Pop", "Rock" }, options.ToArray());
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

            Assert.Equal(expected, music.DisplayedTracks.Select(track => track.Title).ToArray());
        }

        [Fact]
        public async Task GenreSearchAndStatusCombineAsAndConditions()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;

            music.SelectedGenre = "Rock";
            Assert.Equal(new[] { "Alpha", "Gamma" }, music.DisplayedTracks.Select(track => track.Title).ToArray());

            music.SearchText = "gam";
            Assert.Equal(new[] { "Gamma" }, music.DisplayedTracks.Select(track => track.Title).ToArray());

            music.SelectedStatus = MusicStatusFilter.Processed;
            Assert.True(music.HasNoMatchingTracks);
            Assert.True(music.HasTracks);
            Assert.Empty(music.DisplayedTracks);
        }

        [Fact]
        public async Task SearchNarrowsTheListToTheMatchingSong()
        {
            await using var host = await CreateHostAsync();

            host.ViewModel.Music.SearchText = "delta";

            Assert.Equal("Delta", Assert.Single(host.ViewModel.Music.DisplayedTracks).Title);
        }

        [Fact]
        public async Task EmptyLibraryShowsTheMusicHeadingWithoutTheNoMatchState()
        {
            await using var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playback: null,
                dispatcher: null);
            await host.InitializeAsync();

            var music = host.ViewModel.Music;
            Assert.False(music.HasTracks);
            Assert.False(music.HasNoMatchingTracks);
            Assert.Equal("Music", music.HeadingText);
            Assert.Equal("Manage your songs and their details.", music.SubtitleText);
        }

        [Fact]
        public async Task LibraryWithSongsUsesTheUploadedSongsHeading()
        {
            await using var host = await CreateHostAsync();

            Assert.True(host.ViewModel.Music.HasTracks);
            Assert.Equal("Uploaded songs", host.ViewModel.Music.HeadingText);
            Assert.Equal("Tap a song to play it, or use the pencil to edit it.", host.ViewModel.Music.SubtitleText);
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
        public async Task SelectedGenreIsClearedWhenItsLastSongIsRemoved()
        {
            await using var host = await CreateHostAsync();
            var music = host.ViewModel.Music;
            music.SelectedGenre = "Jazz";
            host.Server.OwnedTracks.RemoveAll(track => track.Tags.Contains("Jazz"));

            await host.InitializeAsync();

            Assert.Null(music.SelectedGenre);
            Assert.DoesNotContain("Jazz", music.GenreOptions);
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

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange([
                LibrarySeed.Track(1, "Alpha", TrackAudioStatus.Completed, "Rock"),
                LibrarySeed.Track(2, "Beta", TrackAudioStatus.Pending, "Jazz"),
                LibrarySeed.Track(3, "Gamma", TrackAudioStatus.Processing, "Rock", "Pop"),
                LibrarySeed.Track(4, "Delta", TrackAudioStatus.Failed),
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playback: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
