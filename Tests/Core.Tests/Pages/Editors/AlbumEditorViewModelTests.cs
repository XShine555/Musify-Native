using System.Text.Json;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class AlbumEditorViewModelTests
    {
        [Fact]
        public async Task TitleIsCheckedBeforeTheCoverAndNothingIsSent()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "   ";
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Enter an album title.", editor.ValidationMessage);
            Assert.True(editor.HasValidationMessage);
            Assert.DoesNotContain(
                host.Server.Requests,
                request => request.Method == HttpMethod.Post && request.Path == "/api/albums");
        }

        [Fact]
        public async Task CoverIsRequiredToCreateAnAlbum()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Night";

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Choose a cover image to create an album.", editor.ValidationMessage);
            Assert.True(editor.ShowCoverHint);
        }

        [Theory]
        [InlineData("1899")]
        [InlineData("2101")]
        [InlineData("19x0")]
        public async Task ReleaseYearOutsideTheSupportedRangeIsRejected(string year)
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Night";
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));
            editor.ReleaseYearText = year;

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Enter a release year between 1900 and 2100.", editor.ValidationMessage);
            Assert.DoesNotContain(
                host.Server.Requests,
                request => request.Path == "/api/albums" && request.Method == HttpMethod.Post);
        }

        [Fact]
        public async Task BlankOptionalFieldsCreateTheAlbumAndReturnToAlbums()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "  My album  ";
            editor.Description = "   ";
            editor.ReleaseYearText = "  ";
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            var album = Assert.Single(host.Server.OwnedAlbums);
            Assert.Equal("My album", album.Title);
            var body = JsonElement.Parse(host.Server.Requests
                .Single(request => request.Method == HttpMethod.Post && request.Path == "/api/albums")
                .Body!);
            Assert.Equal(JsonValueKind.Null, body.GetProperty("description").ValueKind);
            Assert.Equal(JsonValueKind.Null, body.GetProperty("releaseYear").ValueKind);
            Assert.Equal(1, storage.RequestCount);
            Assert.Equal(NativeRoute.Albums, host.Navigation.CurrentRoute);
            Assert.Equal(string.Empty, editor.Title);
            Assert.Equal(string.Empty, editor.ValidationMessage);
        }

        [Fact]
        public async Task ZeroByteCoverIsReportedWithoutCreatingAnAlbum()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Silent";
            editor.SetCover(TestUploads.Cover(size: 0, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("The selected cover image has no readable content.", editor.ValidationMessage);
            Assert.False(editor.IsSaving);
            Assert.Empty(host.Server.OwnedAlbums);
        }

        [Fact]
        public async Task SelectingSongsUpdatesTheCountAndTheAvailableAndAddedLists()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            var alpha = host.ViewModel.Library.MyTracks[0];
            var beta = host.ViewModel.Library.MyTracks[1];

            editor.AddSong(alpha);
            Assert.True(alpha.IsAlbumTrackSelected);
            Assert.Contains("1 song", editor.SelectedSongsText, StringComparison.Ordinal);

            editor.SongSearchText = "bet";
            Assert.Equal(new[] { alpha }, editor.AddedSongs.ToArray());
            Assert.Equal(new[] { beta }, editor.AvailableSongs.ToArray());
            Assert.Equal(new[] { beta }, editor.MatchingSongs.ToArray());

            editor.RemoveSong(alpha);
            Assert.False(alpha.IsAlbumTrackSelected);
            editor.AddSong(alpha);
            editor.AddSong(beta);
            editor.ClearSongSelection();
            Assert.False(alpha.IsAlbumTrackSelected || beta.IsAlbumTrackSelected);
            Assert.Empty(editor.AddedSongs);
        }

        [Fact]
        public async Task CompactLayoutMovesFromDetailsToSongsAndBackWithoutSaving()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Steps";

            await editor.MobileSubmitCommand.ExecuteAsync(null);
            Assert.True(editor.IsChoosingSongs);
            Assert.False(editor.IsDetailsStep);
            Assert.Equal("Choose songs", editor.MobileHeaderTitle);
            Assert.Equal("Create album", editor.MobileSubmitText);

            editor.MobileBackCommand.Execute(null);
            Assert.True(editor.IsDetailsStep);
            Assert.Equal("Create album", editor.MobileHeaderTitle);
            Assert.Equal("Choose songs", editor.MobileSubmitText);
            Assert.Empty(host.Server.OwnedAlbums);
        }

        [Fact]
        public async Task SubmittingTheSongStepSavesAndReportsAMissingCover()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Steps";
            await editor.MobileSubmitCommand.ExecuteAsync(null);

            await editor.MobileSubmitCommand.ExecuteAsync(null);

            Assert.Equal("Choose a cover image to create an album.", editor.ValidationMessage);
        }

        [Fact]
        public async Task ResetForCreationClearsEveryField()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Album;
            editor.Title = "Old";
            editor.ReleaseYearText = "2001";
            editor.SongSearchText = "x";
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));
            editor.ShowValidation("Check the form.");
            await editor.MobileSubmitCommand.ExecuteAsync(null);

            editor.ResetForCreation();

            Assert.Equal(string.Empty, editor.Title);
            Assert.Equal(string.Empty, editor.ReleaseYearText);
            Assert.Equal(string.Empty, editor.SongSearchText);
            Assert.True(editor.ShowCoverHint);
            Assert.False(editor.HasValidationMessage);
            Assert.True(editor.IsDetailsStep);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange([
                LibrarySeed.Track(1, "Alpha", status: TrackAudioStatus.Completed),
                LibrarySeed.Track(2, "Beta", status: TrackAudioStatus.Completed)
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: new LocalOnlyQueue(), playBack: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
