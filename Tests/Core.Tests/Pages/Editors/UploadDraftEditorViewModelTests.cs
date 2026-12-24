using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Editors
{
    public sealed class UploadDraftEditorViewModelTests
    {
        readonly UploadBatchViewModel _batch = new UploadBatchViewModel(new DelegateTrackUploader((_, _) => Task.FromResult<string?>(null)), new RecordingErrorReporter());

        [Fact]
        public void OpenLoadsTheDraftValuesAndItsPosition()
        {
            var draft = _batch.Add(TestUploads.Audio("Song.mp3", size: 3));
            draft.Tags = ["Rock"];
            draft.IsExplicit = true;
            var editor = new UploadDraftEditorViewModel();

            editor.Open(draft, 2, 5);

            Assert.True(editor.IsOpen);
            Assert.Same(draft, editor.Draft);
            Assert.Equal("Song", editor.Title);
            Assert.Equal(new[] { "Rock" }, editor.Tags.ToArray());
            Assert.True(editor.IsExplicit);
            Assert.Equal($"File 2 of 5 · {draft.Audio.Name}", editor.FileCountText);
            Assert.False(editor.HasValidationMessage);
        }

        [Fact]
        public void BlankTitleIsRefusedAndTheDraftKeepsItsValues()
        {
            var draft = _batch.Add(TestUploads.Audio("Song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);
            editor.Title = "   ";

            var saved = editor.TrySave();

            Assert.False(saved);
            Assert.Equal("Enter a song title.", editor.ValidationMessage);
            Assert.True(editor.HasValidationMessage);
            Assert.Equal("Song", draft.Title);
        }

        [Fact]
        public void SaveCopiesTrimmedValuesOntoTheDraft()
        {
            var draft = _batch.Add(TestUploads.Audio("Song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);
            var cover = TestUploads.Cover(size: 3, name: "cover.png");
            editor.Title = "  New name  ";
            editor.Tags = ["Pop"];
            editor.IsExplicit = true;
            editor.SetCover(cover);

            var saved = editor.TrySave();

            Assert.True(saved);
            Assert.Equal("New name", draft.Title);
            Assert.Equal(new[] { "Pop" }, draft.Tags.ToArray());
            Assert.True(draft.IsExplicit);
            Assert.Same(cover, draft.Cover);
            Assert.Equal("Ready", draft.Status);
        }

        [Fact]
        public void SaveWithoutANewCoverKeepsTheDraftsExistingCover()
        {
            var existing = TestUploads.Cover(size: 7, name: "cover.png");
            var draft = _batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            draft.Cover = existing;
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);

            Assert.True(editor.TrySave());

            Assert.Same(existing, draft.Cover);
        }

        [Fact]
        public void CloseDiscardsUnsavedEdits()
        {
            var draft = _batch.Add(TestUploads.Audio("Song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);
            editor.Title = "Discarded";
            editor.ShowValidation("Pending message.");

            editor.Close();

            Assert.False(editor.IsOpen);
            Assert.Null(editor.Draft);
            Assert.Equal("Song", draft.Title);
            Assert.False(editor.HasValidationMessage);
        }

        [Fact]
        public void CloseCommandClosesThePanel()
        {
            var draft = _batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);

            editor.CloseCommand.Execute(null);

            Assert.False(editor.IsOpen);
        }

        [Fact]
        public void SavingClosesTheEditorOnlyWhenTheDraftIsValid()
        {
            var draft = _batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);

            editor.Title = " ";
            editor.SaveCommand.Execute(null);
            Assert.True(editor.IsOpen);

            editor.Title = "Renamed";
            editor.SaveCommand.Execute(null);

            Assert.False(editor.IsOpen);
            Assert.Equal("Renamed", draft.Title);
        }

        [Fact]
        public void ThePreviewShowsTheNewCoverBeforeItIsSaved()
        {
            var saved = TestUploads.Cover(size: 7, name: "saved.png");
            var chosen = TestUploads.Cover(size: 9, name: "chosen.png");
            var draft = _batch.Add(TestUploads.Audio(name: "song.mp3", size: 3));
            draft.Cover = saved;
            var editor = new UploadDraftEditorViewModel();
            editor.Open(draft, 1, 1);
            Assert.Same(saved, editor.PreviewCover);

            editor.SetCover(chosen);

            Assert.Same(chosen, editor.PreviewCover);
            Assert.Same(saved, draft.Cover);
        }

        [Fact]
        public void OpeningAnotherDraftStartsWithoutAPendingCover()
        {
            var first = _batch.Add(TestUploads.Audio("first.mp3", size: 3));
            var second = _batch.Add(TestUploads.Audio("second.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            editor.Open(first, 1, 2);
            editor.SetCover(TestUploads.Cover(size: 3, name: "cover.png"));

            editor.Open(second, 2, 2);

            Assert.Null(editor.CoverAsset);
            Assert.Equal("second", editor.Title);
            Assert.StartsWith("File 2 of 2 · ", editor.FileCountText, StringComparison.Ordinal);
        }
    }
}
