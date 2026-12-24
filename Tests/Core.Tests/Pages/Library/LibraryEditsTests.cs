using System.Net;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Pages.Library
{
    public sealed class LibraryEditsTests
    {
        [Fact]
        public async Task AddingASongToAPlaylistKeepsTheCurrentPageAndConfirmsIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists).Playlist!;
            host.Navigation.Navigate(NativeRoute.Search, recordHistory: true);

            var outcome = await library.Edits.AddTrackToPlaylistAsync(
                playlist.Id,
                library.MyTracks[0].Id,
                TestContext.Current.CancellationToken);

            Assert.True(outcome.IsSuccess);
            Assert.Equal(NativeRoute.Search, host.Navigation.CurrentRoute);
            Assert.Null(library.SelectedCollection);
            Assert.Equal("Added to Mix.", library.Edits.PlaylistActionMessage);
        }

        [Fact]
        public async Task AddingASongToTheOpenPlaylistShowsIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists);
            await library.OpenAsync(playlist, TestContext.Current.CancellationToken);

            await library.Edits.AddTrackToPlaylistAsync(
                playlist.Playlist!.Id,
                library.MyTracks[0].Id,
                TestContext.Current.CancellationToken);

            Assert.Equal(["Alpha"], library.SelectedCollection!.Tracks.Select(track => track.Title));
        }

        [Fact]
        public async Task ADeletedPlaylistDisappearsWhenTheLibraryCannotRefresh()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists).Playlist!;
            host.Server.Intercept = request => request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;

            var outcome = await library.Edits.DeletePlaylistAsync(
                playlist.Id,
                TestContext.Current.CancellationToken);

            Assert.True(outcome.IsSuccess);
            Assert.Empty(library.Playlists);
            Assert.Equal(NativeRoute.Library, host.Navigation.CurrentRoute);
        }

        [Theory]
        [InlineData(ResourceRole.Owner, true, false)]
        [InlineData(ResourceRole.CoAuthor, false, true)]
        [InlineData(ResourceRole.None, false, false)]
        public async Task TheRoleDecidesWhetherAPlaylistIsDeletedOrLeft(ResourceRole role, bool canDelete, bool canLeave)
        {
            await using var host = await CreateHostAsync(role);
            var library = host.ViewModel.Library;
            var playlist = Assert.Single(library.Playlists).Playlist;

            Assert.Equal(canDelete, library.CanDeletePlaylist(playlist));
            Assert.Equal(canLeave, library.CanLeavePlaylist(playlist));
        }

        static async Task<ViewModelHost> CreateHostAsync(ResourceRole role)
        {
            var server = new LibraryServer();
            var playlist = LibrarySeed.Playlist(1, "Mix", description: null) with { Role = role };
            server.OwnedPlaylists.Add(playlist);
            server.PlaylistTracks[playlist.Id] = [];
            server.OwnedTracks.Add(TestData.Track(1, owner: LibraryServer.OwnerId, title: "Alpha"));
            var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();

            return host;
        }
    }
}
