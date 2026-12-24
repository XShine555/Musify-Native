using System.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Albums
{
    public sealed class AlbumsViewModelTests
    {
        [Fact]
        public async Task ItemsAreTheLibraryAlbumsAndHasAlbumsFollowsThem()
        {
            var server = new LibraryServer();
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();
            var albums = host.ViewModel.Albums;
            var notified = new List<string?>();
            albums.PropertyChanged += (_, eventArgs) => notified.Add(eventArgs.PropertyName);
            Assert.False(albums.HasAlbums);

            server.OwnedAlbums.Add(LibrarySeed.Album(1, "First Album"));
            await host.InitializeAsync();

            Assert.Equal(new[] { "First Album" }, albums.Items.Select(item => item.Title).ToArray());
            Assert.True(albums.HasAlbums);
            Assert.Contains(nameof(AlbumsViewModel.HasAlbums), notified);
        }

        [Fact]
        public async Task AnAlbumCanBeAddedToTheLibraryPlaylistsInTheirOrder()
        {
            var server = new LibraryServer();
            server.OwnedPlaylists.AddRange([
                LibrarySeed.Playlist(1, "Road trip", description: null),
                LibrarySeed.Playlist(2, "Focus", description: null)
            ]);
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            var actions = host.ViewModel.Albums.BuildActions(LibrarySeed.Album(1, "First Album"));

            Assert.Equal(
                [UiText.PlayNext, UiText.AddToQueue, UiText.AddAlbumToPlaylist],
                actions.Select(action => action.Label));
            Assert.Equal([false, false, true], actions.Select(action => action.IsEnabled));
            Assert.Equal(["Road trip", "Focus"], actions[^1].Children.Select(playlist => playlist.Label));
        }

        [Fact]
        public async Task AddingAnAlbumReportsTheNumberOfTracksAdded()
        {
            var album = LibrarySeed.Album(1, "Night Sessions");
            var playlist = LibrarySeed.Playlist(2, "Late", description: null);
            var server = new LibraryServer();
            var track = LibrarySeed.Track(1, "Night song", TrackAudioStatus.Completed, "Rock");
            server.AlbumTracks[album.Id] = [track];
            server.OwnedAlbums.Add(album);
            server.OwnedPlaylists.Add(playlist);
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            await host.ViewModel.Edits.AddAlbumToPlaylistAsync(album.Id, playlist.Id, TestContext.Current.CancellationToken);

            Assert.Equal(
                UiTextFormatter.Format(UiText.AlbumAddedToPlaylistFormat, "Night Sessions", "Late"),
                host.ViewModel.Edits.AlbumActionMessage);
            Assert.Contains(server.Requests,
                request => request.Method == HttpMethod.Get && request.Path == $"/api/albums/{album.Id:D}/tracks");
            Assert.Single(server.Requests,
                request => request.Method == HttpMethod.Post && request.Path == $"/api/playlists/{playlist.Id:D}/tracks");
        }

        [Fact]
        public async Task AddingAnAlbumAlreadyInThePlaylistSaysSo()
        {
            var album = LibrarySeed.Album(1, "Night Sessions");
            var playlist = LibrarySeed.Playlist(2, "Late", description: null);
            var server = new LibraryServer();
            var track = LibrarySeed.Track(1, "Night song", TrackAudioStatus.Completed, "Rock");
            server.AlbumTracks[album.Id] = [track];
            server.PlaylistTracks[playlist.Id] = [track];
            server.OwnedAlbums.Add(album);
            server.OwnedPlaylists.Add(playlist);
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            await host.ViewModel.Edits.AddAlbumToPlaylistAsync(album.Id, playlist.Id, TestContext.Current.CancellationToken);

            Assert.Equal(
                UiTextFormatter.Format(UiText.AlbumAlreadyInPlaylistFormat, "Night Sessions", "Late"),
                host.ViewModel.Edits.AlbumActionMessage);
            Assert.False(host.ViewModel.Shell.HasError);
        }

        [Fact]
        public async Task AddingAnAlbumThatLeftTheLibraryReportsAnError()
        {
            var playlist = LibrarySeed.Playlist(2, "Late", description: null);
            var server = new LibraryServer();
            server.OwnedPlaylists.Add(playlist);
            await using var host = new ViewModelHost(server, signedIn: true);
            await host.InitializeAsync();

            await host.ViewModel.Edits.AddAlbumToPlaylistAsync(Guid.NewGuid(), playlist.Id, TestContext.Current.CancellationToken);

            Assert.True(host.ViewModel.Shell.HasError);
            Assert.Contains("no longer in your library", host.ViewModel.Shell.ErrorMessage, StringComparison.Ordinal);
            Assert.DoesNotContain(
                host.Server.Requests,
                request => request.Method == HttpMethod.Post);
        }
    }
}
