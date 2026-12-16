using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Uploads
{
    public sealed class UploadBatchFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            var requests = new List<string>();
            var streams = new List<MemoryStream>();
            var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            UploadAsset Asset(string name) => new UploadAsset(
                name,
                name.EndsWith(".png", StringComparison.Ordinal) ? "png" : "mp3",
                name.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "audio/mpeg",
                3,
                () =>
                {
                    var stream = new MemoryStream([1, 2, 3]);
                    streams.Add(stream);
                    return Task.FromResult<Stream>(stream);
                });

            var batch = new UploadBatchViewModel(new DelegateTrackUploader(async (request, _) =>
            {
                requests.Add(request.Title);
                if (requests.Count == 1)
                {
                    entered.SetResult();
                    await waiting.Task.WaitAsync(TestContext.Current.CancellationToken);
                }

                return request.Title == "Second" ? "Connection lost after submit" : null;
            }), new RecordingErrorReporter());

            UploadDraftViewModel Ready(string title)
            {
                var draft = batch.Add(Asset(title + ".mp3"));
                draft.Cover = Asset(title + ".png");
                draft.Tags = ["Pop"];

                return draft;
            }

            var first = Ready("First");
            var second = Ready("Second");
            var third = Ready("Third");
            var missingCover = batch.Add(Asset("Incomplete.mp3"));
            var uploading = batch.UploadReadyAsync(TestContext.Current.CancellationToken);
            await entered.Task;
            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);
            batch.Remove(third);

            Check(requests.Count == 1 && batch.Drafts.Contains(third),
                "Concurrent submission and removal cannot change an active batch");

            waiting.SetResult();
            await uploading;

            Check(first.Stage == UploadStage.Uploaded && second.Stage == UploadStage.Error && third.Stage == UploadStage.Draft,
                "A failure preserves completed uploads and stops later requests");
            Check(streams.All(stream => !stream.CanRead), "Audio and cover streams close after success and failure");

            await batch.UploadReadyAsync(TestContext.Current.CancellationToken);

            Check(requests.SequenceEqual(new[] { "First", "Second", "Third" }),
                "Submitting remaining files never resends a failed or completed creation");
            Check(missingCover.Stage == UploadStage.Draft && !missingCover.IsReady,
                "Incomplete files stay in review without upload requests");

            var releaseSnapshot = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var snapshotEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var submittedTitles = new List<string>();
            var frozenBatch = new UploadBatchViewModel(new DelegateTrackUploader(async (request, _) =>
            {
                submittedTitles.Add(request.Title);
                if (submittedTitles.Count == 1)
                {
                    snapshotEntered.SetResult();
                    await releaseSnapshot.Task.WaitAsync(TestContext.Current.CancellationToken);
                }

                return null;
            }), new RecordingErrorReporter());

            foreach (var title in new[] { "One", "Two" })
            {
                var draft = frozenBatch.Add(Asset(title + ".mp3"));
                draft.Cover = Asset(title + ".png");
                draft.Tags = ["Pop"];
            }

            var frozenUpload = frozenBatch.UploadReadyAsync(TestContext.Current.CancellationToken);
            await snapshotEntered.Task;

            frozenBatch.Drafts[1].Title = string.Empty;
            frozenBatch.Drafts[1].Tags = [];
            releaseSnapshot.SetResult();
            await frozenUpload;

            Check(submittedTitles.SequenceEqual(new[] { "One", "Two" }),
                "An active batch submits the reviewed snapshot even if a draft changes asynchronously");
        }
    }
}
