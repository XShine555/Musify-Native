using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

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

            Assert.DoesNotContain(UiText.RemoveFromPlaylist, Labels(menu.BuildTrackActions(listed)));

            await host.ViewModel.Browser.OpenAsync(
                host.ViewModel.Catalog.Playlists[0],
                TestContext.Current.CancellationToken);

            Assert.Contains(UiText.RemoveFromPlaylist, Labels(menu.BuildTrackActions(listed)));
            Assert.DoesNotContain(UiText.RemoveFromPlaylist, Labels(menu.BuildTrackActions(other)));
        }

        [Theory]
        [InlineData(false, 1)]
        [InlineData(true, 0)]
        public async Task APlaylistIsDeletedOnlyAfterItIsConfirmed(bool isConfirmed, int remaining)
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var dialogs = new ScriptedDialogService(isConfirmed);
            var collection = Assert.Single(host.ViewModel.Catalog.Playlists);

            host.ViewModel.MusicMenu.BuildCollectionActions(collection, dialogs)
                .Single(action => action.Label == UiText.DeletePlaylist)
                .Invoke();
            await WaitUntilAsync(() => host.ViewModel.Catalog.Playlists.Count == remaining);

            Assert.Contains("Mix", Assert.Single(dialogs.Questions), StringComparison.Ordinal);
            Assert.Equal(remaining, host.Server.OwnedPlaylists.Count);
        }

        [Fact]
        public async Task ACoAuthorLeavesAPlaylistInsteadOfDeletingIt()
        {
            await using var host = await CreateHostAsync(ResourceRole.CoAuthor);
            var collection = Assert.Single(host.ViewModel.Catalog.Playlists);

            var labels = Labels(host.ViewModel.MusicMenu.BuildCollectionActions(
                collection,
                new ScriptedDialogService(isConfirmed: true)));

            Assert.Contains(UiText.LeavePlaylist, labels);
            Assert.DoesNotContain(UiText.DeletePlaylist, labels);
        }

        [Fact]
        public async Task ASongIsAddedToTheChosenPlaylist()
        {
            await using var host = await CreateHostAsync(ResourceRole.Owner);
            var other = host.ViewModel.Catalog.MyTracks.Single(track => track.Title == "Beta");
            var playlistId = host.Server.OwnedPlaylists[0].Id;

            host.ViewModel.MusicMenu.BuildTrackActions(other)
                .Single(action => action.Label == UiText.AddToPlaylist)
                .Children.Single(playlist => playlist.Label == "Mix")
                .Invoke();
            await WaitUntilAsync(() => host.Server.PlaylistTracks[playlistId].Count == 2);

            Assert.Contains(host.Server.PlaylistTracks[playlistId], track => track.Title == "Beta");
        }

        [Fact]
        public async Task AVisitorCannotSaveOrCollectASong()
        {
            var server = new LibraryServer();
            await using var host = new ViewModelHost(server, signedIn: false);
            await host.InitializeAsync();
            var track = host.ViewModel.TrackRows.CreateTrack(TestData.Track(1, owner: "someone", title: "Alpha"));

            var labels = Labels(host.ViewModel.MusicMenu.BuildTrackActions(track));

            Assert.Equal([UiText.PlayNow, UiText.PlayNext, UiText.AddToQueue], labels);
        }

        static string[] Labels(IReadOnlyList<MenuAction> actions) => actions.Select(action => action.Label).ToArray();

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
