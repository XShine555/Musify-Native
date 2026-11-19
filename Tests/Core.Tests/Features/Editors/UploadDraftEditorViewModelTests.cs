using Musify.Native.Core.Features.Editors;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Features.Editors
{
    /// <summary>The per-file details panel: values reach the draft only on a successful save, and closing discards edits.</summary>
    public sealed class UploadDraftEditorViewModelTests
    {
        readonly UploadBatchViewModel _batch = new UploadBatchViewModel(_ => Task.FromResult<string?>(null));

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
            Assert.Equal("File 2 of 5", editor.FileCountText);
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
        public void CloseDiscardsUnsavedEditsAndRaisesClosed()
        {
            var draft = _batch.Add(TestUploads.Audio("Song.mp3", size: 3));
            var editor = new UploadDraftEditorViewModel();
            var closed = 0;
            editor.Closed += () => closed++;
            editor.Open(draft, 1, 1);
            editor.Title = "Discarded";
            editor.ShowValidation("Pending message.");

            editor.Close();

            Assert.False(editor.IsOpen);
            Assert.Null(editor.Draft);
            Assert.Equal("Song", draft.Title);
            Assert.False(editor.HasValidationMessage);
            Assert.Equal(1, closed);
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
            Assert.Equal("File 2 of 2", editor.FileCountText);
        }
    }
}
