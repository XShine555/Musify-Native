using System.Net;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.PlayBack.Queues;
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
            var draft = upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            draft.Stage = UploadStage.Error;

            Assert.False(upload.OpenEditor(draft));
            Assert.False(upload.Editor.IsOpen);
        }

        [Fact]
        public async Task EditableDraftOpensWithItsPositionInTheBatch()
        {
            await using var host = await CreateHostAsync();
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
            var draft = upload.Batch.Add(TestUploads.Audio("song.mp3", size: 3));
            upload.OpenEditor(draft);

            upload.RequestRemoval(draft);

            Assert.True(upload.IsRemovalOpen);
            Assert.Equal("Remove ‘song’ from this upload?", upload.RemovalMessage);
            Assert.Same(draft, upload.ConfirmRemoval());
            Assert.Empty(upload.Batch.Drafts);
            Assert.False(upload.Editor.IsOpen);
            Assert.Null(upload.ConfirmRemoval());
        }

        [Fact]
        public async Task ConfirmWithoutARequestedRemovalChangesNothing()
        {
            await using var host = await CreateHostAsync();
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
            upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            Assert.Null(upload.ConfirmRemoval());
            Assert.Single(upload.Batch.Drafts);
        }

        [Fact]
        public async Task PublishingThroughTheLibraryCreatesTheSongAndMarksTheDraftUploaded()
        {
            await using var storage = new TestUploadServer();
            await using var host = await CreateHostAsync();
            host.Server.StorageUploadUrl = storage.UploadUrl;
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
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
            var upload = new UploadViewModel(host.ViewModel.Library, host.ViewModel.Shell);
            upload.Batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            await upload.UploadCommand.ExecuteAsync(null);

            Assert.DoesNotContain(host.Server.Requests, request => request.Path == "/api/tracks/upload-urls");
            Assert.False(upload.IsErrorVisible);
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
    }
}
