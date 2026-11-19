using System.Net;
using System.Text.Json;
using Musify.Native.Core.Features.Editors;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Features.Editors
{
    /// <summary>The song editor: loading a row, save rules, cover handling, and returning to Music after a save.</summary>
    public sealed class TrackEditorViewModelTests
    {
        [Fact]
        public async Task OpeningASongLoadsItsFormAndPosition()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;

            host.ViewModel.Library.Editor.OpenTrackEditor(host.ViewModel.Library.MyTracks[0]);

            Assert.Equal("Alpha", editor.Title);
            Assert.Equal(new[] { "Rock" }, editor.Tags.ToArray());
            Assert.Equal("Song 1 of 2", editor.SongPositionText);
            Assert.True(editor.CanSave);
            Assert.Equal("Save changes", editor.SaveLabel);
            Assert.False(editor.IsExplicit);
            Assert.Equal(NativeRoute.TrackEditor, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task SaveNeedsANonBlankTitleAndAtLeastOneGenre()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[0]);

            editor.Title = "   ";
            Assert.False(editor.CanSave);
            editor.Title = "Alpha";
            editor.Tags = [];
            Assert.False(editor.CanSave);
            editor.Tags = ["Pop"];
            Assert.True(editor.CanSave);
        }

        [Fact]
        public async Task InlineLayoutUsesTheShortSaveLabel()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[0]);

            editor.IsInlineLayout = true;

            Assert.Equal("Save", editor.SaveLabel);
        }

        [Fact]
        public async Task SaveSendsTheTrimmedTitleAndGenresThenReturnsToMusic()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            editor.Title = "  Renamed  ";
            editor.Tags = ["Pop", "Rock"];

            await editor.SaveCommand.ExecuteAsync(null);

            var putRequest = Assert.Single(host.Server.Requests, request => request.Method == HttpMethod.Put);
            var body = JsonDocument.Parse(putRequest.Body!).RootElement;
            Assert.Equal("Renamed", body.GetProperty("title").GetString());
            Assert.Equal(
                new[] { "Pop", "Rock" },
                body.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).ToArray());
            Assert.Equal("Renamed", host.Server.OwnedTracks[0].Title);
            Assert.Equal(string.Empty, editor.ValidationMessage);
            Assert.Equal(NativeRoute.Music, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ServerFailureKeepsTheEditorOpenWithItsDraft()
        {
            await using var host = await CreateHostAsync();
            host.Server.Intercept = request => request.Method == HttpMethod.Put
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            editor.Title = "Unsaved";

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.True(editor.HasValidationMessage);
            Assert.False(editor.IsSaving);
            Assert.Equal("Unsaved", editor.Title);
            Assert.Equal(NativeRoute.TrackEditor, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ChosenCoverIsUploadedBeforeTheSongUpdate()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal(1, storage.RequestCount);
            Assert.Single(
                host.Server.Requests,
                request => request.Method == HttpMethod.Post && request.Path == "/api/tracks/upload-picture");
            Assert.Single(
                host.Server.Requests,
                request => request.Method == HttpMethod.Put && request.Path == $"/api/tracks/{library.MyTracks[0].Id:D}");
            Assert.Equal(NativeRoute.Music, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task ZeroByteCoverIsRejectedWithoutAnUpdate()
        {
            await using var host = await CreateHostAsync();
            var library = host.ViewModel.Library;
            library.Editor.OpenTrackEditor(library.MyTracks[0]);
            var editor = library.Editor.Track;
            editor.SetCover(TestUploads.Cover(size: 0, name: "cover.png"));

            await editor.SaveCommand.ExecuteAsync(null);

            Assert.Equal("The selected cover image has no readable content.", editor.ValidationMessage);
            Assert.DoesNotContain(host.Server.Requests, request => request.Method == HttpMethod.Put);
        }

        [Fact]
        public async Task CoverPlaceholderHidesOnceACoverIsChosen()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[0]);

            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            Assert.False(editor.ShowCoverPlaceholder);
        }

        [Fact]
        public async Task ClearEmptiesTheFormAndTheSongPosition()
        {
            await using var host = await CreateHostAsync();
            var editor = host.ViewModel.Library.Editor.Track;
            editor.Load(host.ViewModel.Library.MyTracks[1]);

            editor.Clear();

            Assert.Null(editor.Track);
            Assert.Equal(string.Empty, editor.Title);
            Assert.Empty(editor.Tags);
            Assert.Equal(string.Empty, editor.SongPositionText);
            Assert.False(editor.CanSave);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var server = new LibraryServer();
            server.OwnedTracks.AddRange([
                LibrarySeed.Track(1, "Alpha", "Completed", "Rock"),
                LibrarySeed.Track(2, "Beta", "Completed", "Jazz")
            ]);
            var host = new ViewModelHost(server, signedIn: true, remoteQueue: null, playback: null, dispatcher: null);
            await host.InitializeAsync();
            return host;
        }
    }
}
