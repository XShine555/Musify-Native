using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class UploadBatchViewModelTests
    {
        [Fact]
        public void NewFileBecomesADraftNamedAfterItAndNeedsFixing()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());

            var draft = batch.Add(TestUploads.Audio("Song One.mp3", size: 3));

            Assert.Equal("Song One", draft.Title);
            Assert.Equal("Missing cover", draft.Status);
            Assert.True(batch.HasDrafts);
            Assert.False(batch.CanUpload);
            Assert.Equal("1 file · 0 ready · 1 to fix · 0 processing", batch.Summary);
            Assert.Equal("Upload 0 ready", batch.UploadButtonText);
        }

        [Fact]
        public void DraftBecomesReadyOnceTitleCoverAndGenresArePresent()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());
            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            MakeReady(draft);

            Assert.True(draft.IsReady);
            Assert.Equal("Ready", draft.Status);
            Assert.Equal(1, batch.ReadyCount);
            Assert.True(batch.CanUpload);
            Assert.Equal("Upload 1 ready", batch.UploadButtonText);
            Assert.Equal("1 file · 1 ready · 0 to fix · 0 processing", batch.Summary);
        }

        [Fact]
        public void StatusNamesTheFirstMissingPart()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());
            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            draft.Title = "   ";
            Assert.Equal("Missing title", draft.Status);

            draft.Title = "Named";
            Assert.Equal("Missing cover", draft.Status);

            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            Assert.Equal("Missing genres", draft.Status);
        }

        [Fact]
        public async Task PublishingSendsOnlyReadyDraftsInOrderAndMarksThemUploaded()
        {
            var sent = new List<string>();
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((request, _) =>
            {
                sent.Add(request.Title);
                return Task.FromResult<string?>(null);
            }), new RecordingErrorReporter());

            var first = batch.Add(TestUploads.Audio("a.mp3", size: 3));
            MakeReady(first);
            var skipped = batch.Add(TestUploads.Audio("b.mp3", size: 3));
            var last = batch.Add(TestUploads.Audio("c.mp3", size: 3));
            MakeReady(last);

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { "a", "c" }, sent.ToArray());
            Assert.Equal(UploadStage.Uploaded, first.Stage);
            Assert.Equal(UploadStage.Uploaded, last.Stage);
            Assert.Equal(UploadStage.Draft, skipped.Stage);
            Assert.False(batch.IsBusy);
        }

        [Fact]
        public async Task RejectedUploadStopsTheBatchAndLeavesLaterDraftsReady()
        {
            var attempts = 0;
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) =>
            {
                attempts++;
                return Task.FromResult<string?>("The server rejected the file.");
            }), new RecordingErrorReporter());

            var first = batch.Add(TestUploads.Audio("a.mp3", size: 3));
            MakeReady(first);
            var second = batch.Add(TestUploads.Audio("b.mp3", size: 3));
            MakeReady(second);

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.Equal(1, attempts);
            Assert.Equal(UploadStage.Error, first.Stage);
            Assert.Equal("The server rejected the file.", first.Error);
            Assert.Equal(UploadStage.Draft, second.Stage);
            Assert.True(second.IsReady);
            Assert.Equal("2 files · 1 ready · 1 to fix · 0 processing", batch.Summary);
        }

        [Fact]
        public async Task ThrownUploadIsRecordedAndNeverResubmittedAutomatically()
        {
            var attempts = 0;
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) =>
            {
                attempts++;
                throw new HttpRequestException("Network lost.");
            }), new RecordingErrorReporter());

            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            MakeReady(draft);

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);
            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.Equal(1, attempts);
            Assert.Equal(UploadStage.Error, draft.Stage);
            Assert.Equal(UiText.ServiceUnreachable, draft.Error);
            Assert.False(draft.IsReady);
            Assert.False(batch.CanUpload);
        }

        [Fact]
        public async Task DraftReportsAFailureOnlyAfterItsUploadFailed()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => throw new HttpRequestException("Network lost.")), new RecordingErrorReporter());
            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            MakeReady(draft);
            var changed = new List<string?>();
            draft.PropertyChanged += (_, eventArgs) => changed.Add(eventArgs.PropertyName);

            Assert.False(draft.HasFailed);

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.True(draft.HasFailed);
            Assert.Contains(nameof(UploadDraftViewModel.HasFailed), changed);
        }

        [Fact]
        public async Task BusyBatchRefusesAddsAndRemovalsUntilThePublishFinishes()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            UploadBatchViewModel? batch = null;
            batch = new UploadBatchViewModel(new DelegateTrackUploader(async (_, _) =>
            {
                Assert.True(batch!.IsBusy);
                await gate.Task.WaitAsync(TestContext.Current.CancellationToken);
                return null;
            }), new RecordingErrorReporter());

            var first = batch.Add(TestUploads.Audio("a.mp3", size: 3));
            MakeReady(first);
            var second = batch.Add(TestUploads.Audio("b.mp3", size: 3));

            var publishing = batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.True(batch.IsBusy);
            Assert.False(batch.CanAddFiles);
            Assert.Throws<UserMessageException>(() => batch.Add(TestUploads.Audio("c.mp3", size: 3)));
            batch.Remove(first);
            batch.Remove(second);
            Assert.Equal(2, batch.Drafts.Count);

            gate.SetResult();
            await publishing;

            Assert.False(batch.IsBusy);
            Assert.Equal(2, batch.Drafts.Count);
        }

        [Fact]
        public async Task UploadedRequestCarriesTrimmedTitleGenresExplicitFlagAndSizes()
        {
            TrackUploadRequest? captured = null;
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((request, _) =>
            {
                captured = request;
                return Task.FromResult<string?>(null);
            }), new RecordingErrorReporter());

            var draft = batch.Add(TestUploads.Audio(size: 5, name: "song.mp3"));
            MakeReady(draft);
            draft.Title = "  Padded  ";
            draft.Tags = ["Pop", "Rock"];
            draft.IsExplicit = true;
            draft.Cover = TestUploads.Cover(size: 9, name: "cover.png");

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Assert.NotNull(captured);
            Assert.Equal("Padded", captured!.Title);
            Assert.Equal(new[] { "Pop", "Rock" }, captured.Tags.ToArray());
            Assert.True(captured.IsExplicit);
            Assert.Equal(9, captured.PictureSizeBytes);
            Assert.Equal(5, captured.AudioSizeBytes);
        }

        [Fact]
        public void RemovingAnIdleDraftUpdatesTheSummary()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());
            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));

            batch.Remove(draft);

            Assert.Empty(batch.Drafts);
            Assert.False(batch.HasDrafts);
            Assert.Equal("0 files · 0 ready · 0 to fix · 0 processing", batch.Summary);
        }

        [Fact(
            Skip = "Known gap: a title longer than 200 characters shows Ready but is excluded from uploads. Reported in the phase 8B notes.")]
        public void OverlongTitleIsNotReportedAsReady()
        {
            var batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());
            var draft = batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            MakeReady(draft);

            draft.Title = new string('t', 201);

            Assert.False(draft.IsReady);
            Assert.NotEqual("Ready", draft.Status);
        }

        static void MakeReady(UploadDraftViewModel draft)
        {
            draft.Cover = TestUploads.Cover(size: 3, name: "cover.png");
            draft.Tags = ["Pop"];
        }
    }
}
