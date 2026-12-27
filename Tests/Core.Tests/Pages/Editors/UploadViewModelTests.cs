using System.Net;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class UploadViewModelTests
    {
        [Fact]
        public async Task NonEditableDraftCannotBeOpened()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            draft.Stage = UploadStage.Error;

            Assert.False(upload.OpenEditor(draft));
            Assert.False(upload.Editor.IsOpen);
        }

        [Fact]
        public async Task EditableDraftOpensWithItsPositionInTheBatch()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            upload.Batch.Add(TestUploads.Audio("first.mp3", size: 3));
            var second = upload.Batch.Add(TestUploads.Audio("second.mp3", size: 3));

            Assert.True(upload.OpenEditor(second));

            Assert.Same(second, upload.Editor.Draft);
            Assert.StartsWith("File 2 of 2 · ", upload.Editor.FileCountText, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RemovalNeedsConfirmationAndClosesTheEditorShowingThatDraft()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio("song.mp3", size: 3));
            upload.OpenEditor(draft);

            upload.RequestRemoval(draft);

            Assert.True(upload.IsRemovalOpen);
            Assert.Equal("Remove ‘song’ from this upload?", upload.RemovalMessage);

            upload.ConfirmRemovalCommand.Execute(null);

            Assert.Empty(upload.Batch.Drafts);
            Assert.False(upload.Editor.IsOpen);
        }

        [Fact]
        public async Task ConfirmWithoutARequestedRemovalChangesNothing()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            upload.ConfirmRemovalCommand.Execute(null);

            Assert.Single(upload.Batch.Drafts);
        }

        [Fact]
        public async Task FilesPickedBeforeAFailureAreKeptAndTheFailureIsShown()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            var picker = new ScriptedFilePicker(
                [TestUploads.Audio("song.mp3", size: 3)],
                new UserMessageException("The second file could not be read."));

            await upload.AddFilesCommand.ExecuteAsync(picker);

            Assert.Single(upload.Batch.Drafts);
            Assert.True(upload.IsErrorVisible);
            Assert.Equal("The second file could not be read.", upload.ErrorMessage);
        }

        [Fact]
        public async Task SongsOverTheSizeLimitAreNamedAndLeftOut()
        {
            const long maximumBytes = 100L * 1024 * 1024;
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            var picker = new ScriptedFilePicker(
                [
                    TestUploads.Audio("live.mp3", maximumBytes + 1),
                    TestUploads.Audio("limit.mp3", maximumBytes),
                    TestUploads.Audio("concert.mp3", maximumBytes + 1)
                ],
                failure: null);

            await upload.AddFilesCommand.ExecuteAsync(picker);

            Assert.Equal("limit.mp3", Assert.Single(upload.Batch.Drafts).Audio.Name);
            Assert.True(upload.IsErrorVisible);
            Assert.Equal("Songs can be up to 100 MB. Not added: live.mp3, concert.mp3", upload.ErrorMessage);
        }

        [Fact]
        public async Task PublishingThroughTheLibraryCreatesTheSongAndMarksTheDraftUploaded()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));
            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            draft.Tags = ["Pop"];

            await upload.UploadCommand.ExecuteAsync(null);

            Assert.Equal(UploadStage.Uploaded, draft.Stage);
            Assert.Equal(2, storage.RequestCount);
            Assert.Equal("track", Assert.Single(host.Server.OwnedTracks).Title);
            Assert.False(upload.IsErrorVisible);
            Assert.Equal(string.Empty, upload.ErrorMessage);
            Assert.NotEqual(NativeRoute.Music, host.Navigation.CurrentRoute);
        }

        [Fact]
        public async Task APublishedSongIsNotMarkedAsFailedWhenTheLibraryCannotRefresh()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            host.Server.Intercept = request => request.RequestUri!.AbsolutePath == "/api/tracks/users/owner"
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));
            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            draft.Tags = ["Pop"];

            await upload.UploadCommand.ExecuteAsync(null);

            Assert.Single(host.Server.OwnedTracks);
            Assert.Equal(UploadStage.Uploaded, draft.Stage);
            Assert.False(upload.IsErrorVisible);
        }

        [Fact]
        public async Task DismissingClosesTheRemovalBeforeTheEditorAndKeepsTheDraft()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));
            upload.OpenEditor(draft);
            upload.RequestRemoval(draft);

            Assert.True(upload.TryDismiss());
            Assert.False(upload.IsRemovalOpen);
            Assert.True(upload.Editor.IsOpen);
            Assert.True(upload.TryDismiss());
            Assert.False(upload.Editor.IsOpen);
            Assert.False(upload.TryDismiss());
            Assert.Single(upload.Batch.Drafts);
        }

        [Fact]
        public async Task FailedPublishShowsTheDraftsErrorInTheSession()
        {
            await using var host = await CreateHostAsync();
            host.Server.Intercept = request => request.RequestUri!.AbsolutePath == "/api/tracks/upload-urls"
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : null;
            var upload = host.ViewModel.CreateUpload();
            var draft = upload.Batch.Add(TestUploads.Audio("track.mp3", size: 3));
            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            draft.Tags = ["Pop"];

            await upload.UploadCommand.ExecuteAsync(null);

            Assert.Equal(UploadStage.Error, draft.Stage);
            Assert.False(string.IsNullOrWhiteSpace(draft.Error));
            Assert.True(upload.IsErrorVisible);
            Assert.Equal(draft.Error, upload.ErrorMessage);
            Assert.Empty(host.Server.OwnedTracks);
        }

        [Fact]
        public async Task PublishWithoutReadyDraftsSendsNothing()
        {
            await using var host = await CreateHostAsync();
            var upload = host.ViewModel.CreateUpload();
            upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            await upload.UploadCommand.ExecuteAsync(null);

            Assert.DoesNotContain(host.Server.Requests, request => request.Path == "/api/tracks/upload-urls");
            Assert.False(upload.IsErrorVisible);
        }

        static async Task<ViewModelHost> CreateHostAsync()
        {
            var host = new ViewModelHost(new LibraryServer(), signedIn: true);
            await host.InitializeAsync();
            return host;
        }
    }
}
