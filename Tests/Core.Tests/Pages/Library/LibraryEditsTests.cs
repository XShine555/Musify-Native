using System.Net;
using Musify.Native.Core.Models.CoAuthors;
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
            var playlist = Assert.Single(host.ViewModel.Catalog.Playlists).Playlist!;
            host.Navigation.Navigate(NativeRoute.Search, recordHistory: true);

            var outcome = await host.ViewModel.Edits.AddTrackToPlaylistAsync(
                playlist.Id,
                host.ViewModel.Catalog.MyTracks[0].Id,
                TestContext.Current.CancellationToken);

            Assert.True(outcome.IsSuccess);
            Assert.Equal(NativeRoute.Search, host.Navigation.CurrentRoute);
            Assert.Null(host.ViewModel.Browser.Selected);
            Assert.Equal("Added to Mix.", host.ViewModel.Edits.PlaylistActionMessage);
        }

        [Fact]
        public async Task AddingASongToTheOpenPlaylistShowsIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var playlist = Assert.Single(host.ViewModel.Catalog.Playlists);
            await host.ViewModel.Browser.OpenAsync(playlist, TestContext.Current.CancellationToken);

            await host.ViewModel.Edits.AddTrackToPlaylistAsync(
                playlist.Playlist!.Id,
                host.ViewModel.Catalog.MyTracks[0].Id,
                TestContext.Current.CancellationToken);

            Assert.Equal(["Alpha"], host.ViewModel.Browser.Selected!.Tracks.Select(track => track.Title));
        }

        [Fact]
        public async Task ADeletedPlaylistDisappearsWhenTheLibraryCannotRefresh()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var playlist = Assert.Single(host.ViewModel.Catalog.Playlists).Playlist!;
            host.Server.Intercept = request => request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;

            var outcome = await host.ViewModel.Edits.DeletePlaylistAsync(
                playlist.Id,
                TestContext.Current.CancellationToken);

            Assert.True(outcome.IsSuccess);
            Assert.Empty(host.ViewModel.Catalog.Playlists);
            Assert.Equal(NativeRoute.Library, host.Navigation.CurrentRoute);
        }

        [Theory]
        [InlineData(ResourceRole.Owner, true, false)]
        [InlineData(ResourceRole.CoAuthor, false, true)]
        [InlineData(ResourceRole.None, false, false)]
        public async Task TheRoleDecidesWhetherAPlaylistIsDeletedOrLeft(ResourceRole role, bool canDelete, bool canLeave)
        {
            await using var host = await CreateHostAsync(role);
            var playlist = Assert.Single(host.ViewModel.Catalog.Playlists).Playlist;

            Assert.Equal(canDelete, host.ViewModel.PlaylistAccess.CanDelete(playlist));
            Assert.Equal(canLeave, host.ViewModel.PlaylistAccess.CanLeave(playlist));
        }

        static async Task<ViewModelHost> CreateHostAsync(ResourceRole role)
        {
            var server = new LibraryServer();
            var playlist = LibrarySeed.Playlist(1, "Mix", description: null) with { Role = role };
            server.OwnedPlaylists.Add(playlist);
            server.PlaylistTracks[playlist.Id] = [];
            server.OwnedTracks.Add(TestData.Track(1, owner: LibraryServer.OwnerId, title: "Alpha"));
            var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            return host;
        }
    }
}
