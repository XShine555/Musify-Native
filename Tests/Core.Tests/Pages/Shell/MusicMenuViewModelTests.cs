using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class MusicMenuViewModelTests
    {
        [Fact]
        public async Task ASongCanOnlyBeRemovedFromTheOpenPlaylistThatContainsIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var menu = host.ViewModel.MusicMenu;
            var listed = host.ViewModel.Catalog.MyTracks.Single(track => track.Title == "Alpha");
            var other = host.ViewModel.Catalog.MyTracks.Single(track => track.Title == "Beta");

            Assert.Null(menu.FindOpenPlaylistWith(listed));

            await host.ViewModel.Browser.OpenAsync(
                host.ViewModel.Catalog.Playlists[0],
                TestContext.Current.CancellationToken);

            Assert.Equal("Mix", menu.FindOpenPlaylistWith(listed)?.Name);
            Assert.Null(menu.FindOpenPlaylistWith(other));
        }

        [Theory]
        [InlineData(false, 1)]
        [InlineData(true, 0)]
        public async Task APlaylistIsDeletedOnlyAfterItIsConfirmed(bool isConfirmed, int remaining)
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var menu = host.ViewModel.MusicMenu;
            var playlist = Assert.Single(menu.Playlists);
            Assert.True(menu.CanDelete(playlist));
            var asked = 0;

            menu.Delete(playlist, _ =>
            {
                asked++;

                return Task.FromResult(isConfirmed);
            });
            await WaitUntilAsync(() => host.ViewModel.Catalog.Playlists.Count == remaining);

            Assert.Equal(1, asked);
            Assert.Equal(remaining, host.Server.OwnedPlaylists.Count);
        }

        [Fact]
        public async Task ACoAuthorLeavesAPlaylistInsteadOfDeletingIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.CoAuthor);
            var menu = host.ViewModel.MusicMenu;
            var playlist = Assert.Single(menu.Playlists);

            Assert.False(menu.CanDelete(playlist));
            Assert.True(menu.CanLeave(playlist));
        }

        static async Task WaitUntilAsync(Func<bool> condition)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!condition())
                await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
        }

        static async Task<ViewModelHost> CreateHostAsync(ResourceRole role)
        {
            var server = new LibraryServer();
            var playlist = LibrarySeed.Playlist(1, "Mix", description: null) with { Role = role };
            var listed = TestData.Track(1, owner: LibraryServer.OwnerId, title: "Alpha");
            server.OwnedPlaylists.Add(playlist);
            server.PlaylistTracks[playlist.Id] = [listed];
            server.OwnedTracks.AddRange([listed, TestData.Track(2, owner: LibraryServer.OwnerId, title: "Beta")]);
            var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            return host;
        }
    }
}
