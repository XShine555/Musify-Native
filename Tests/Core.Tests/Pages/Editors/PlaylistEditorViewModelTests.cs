using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class PlaylistEditorViewModelTests
    {
        [Fact]
        public async Task BlankNameIsRejectedBeforeAnyRequest()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "   ";

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("Enter a playlist name.", editor.ValidationMessage);
            Assert.True(editor.HasValidationMessage);
            Assert.Empty(Requests(host, HttpMethod.Post, "/api/playlists"));
        }

        [Fact]
        public async Task CreateSendsTheTrimmedNameAndVisibilityThenClosesTheDialog()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "  Road trip  ";
            editor.Description = "   ";
            editor.IsPublic = true;

            await editor.SaveCommand.ExecuteAsync(null);

            var body = JsonElement.Parse(
                Assert.Single(Requests(host, HttpMethod.Post, "/api/playlists")).Body!);
            Assert.Equal("Road trip", body.GetProperty("name").GetString());
            Assert.Equal("Public", body.GetProperty("visibility").GetString());
            Assert.Equal(JsonValueKind.Null, body.GetProperty("description").ValueKind);
            Assert.Equal("Road trip", Assert.Single(host.Server.OwnedPlaylists).Name);
            Assert.Equal(string.Empty, editor.ValidationMessage);
            Assert.Equal(NativeRoute.Library, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ServerFailureKeepsTheDialogOpenWithTheErrorAndNoPlaylist()
        {
            await using var host = await CreateHostAsync();
            host.Server.Intercept = request =>
                request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/playlists"
                    ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    : null;
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "Will fail";

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.True(editor.HasValidationMessage);
            Assert.Empty(host.Server.OwnedPlaylists);
            Assert.True(editor.SaveCommand.CanExecute(null));
        }

        [Fact]
        public async Task AnUnrelatedErrorDuringASaveDoesNotMarkItAsFailed()
        {
            await using var host = await CreateHostAsync();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Server.PathGates["/api/playlists"] = gate.Task;
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "Road trip";

            var saving = editor.SaveCommand.ExecuteAsync(null);
            host.ViewModel.Shell.ReportMessage("The audio could not be played.");
            gate.SetResult();
            await saving;

            Assert.Single(host.Server.OwnedPlaylists);
            Assert.False(editor.HasValidationMessage);
            Assert.Equal(NativeRoute.Library, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task EditingLoadsTheStoredPlaylistAndSendsOnlyTheUpdatedRequest()
        {
            var server = new LibraryServer();
            server.OwnedPlaylists.Add(LibrarySeed.Playlist(1, "Mix", "Old"));
            await using var host = new ViewModelHost(
                server,
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenPlaylistEditor(library.Playlists[0]);
            var editor = library.Editor.Playlist;

            Assert.True(editor.IsEditing);
            Assert.Equal("Edit playlist", editor.DialogTitle);
            Assert.Equal("Save changes", editor.SaveLabel);
            Assert.Equal("Mix", editor.Name);
            Assert.Equal("Old", editor.Description);
            Assert.False(editor.IsPublic);
            Assert.True(editor.ShowExistingCover);

            editor.Name = "Mix v2";
            editor.IsPublic = true;
            await editor.SaveCommand.ExecuteAsync(null);

            var body = JsonElement.Parse(
                Assert.Single(Requests(host, HttpMethod.Put, "/api/playlists/" + library.Playlists[0].Playlist!.Id.ToString("D")))
                    .Body!);
            Assert.Equal("Mix v2", body.GetProperty("name").GetString());
            Assert.Equal("Old", body.GetProperty("description").GetString());
            Assert.Equal("Public", body.GetProperty("visibility").GetString());
            Assert.Equal(PlaylistVisibility.Public, server.OwnedPlaylists[0].Visibility);
        }

        [Fact]
        public async Task CoverWithoutReadableBytesIsReportedBeforeAnyUpload()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "Cover test";
            editor.SetCover(TestUploads.Cover(size: 0, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(
                "Unable to save the playlist: The selected cover image has no readable content.",
                editor.ValidationMessage);
            Assert.Empty(Requests(host, HttpMethod.Post, "/api/playlists/upload-picture"));
            Assert.Empty(host.Server.OwnedPlaylists);
        }

        [Fact]
        public async Task CoverUploadStoresThePictureBeforeCreatingThePlaylist()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "Covered";
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Single(Requests(host, HttpMethod.Post, "/api/playlists/upload-picture"));
            Assert.Equal(1, storage.RequestCount);
            Assert.Equal("Covered", Assert.Single(host.Server.OwnedPlaylists).Name);
            Assert.Equal(string.Empty, editor.ValidationMessage);
        }

        [Fact]
        public async Task ResetForCreationReturnsTheDialogToItsEmptyState()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Playlist;
            editor.Name = "Draft";
            editor.IsPublic = true;
            editor.ShowValidation("Something to fix.");

            editor.ResetForCreation();

            Assert.Equal(string.Empty, editor.Name);
            Assert.Equal(PlaylistVisibility.Private, editor.Visibility);
            Assert.False(editor.HasValidationMessage);
            Assert.True(editor.ShowCoverHint);
            Assert.Equal("Create playlist", editor.DialogTitle);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();
            return host;
        }

        static IReadOnlyList<ServerRequest> Requests(ViewModelHost host, HttpMethod method, string path) =>
            host.Server.Requests.Where(request => request.Method == method && request.Path == path).ToArray();
    }
}
