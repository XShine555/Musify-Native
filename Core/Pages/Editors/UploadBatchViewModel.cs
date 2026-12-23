using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed class UploadBatchViewModel(ITrackUploader uploader, IErrorReporter errors) : ObservableObject
    {
        bool _isBusy;

        public ObservableCollection<UploadDraftViewModel> Drafts { get; } = [];

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (SetProperty(ref _isBusy, value))
                    NotifySummary();
            }
        }

        public int ReadyCount => Drafts.Count(draft => draft.IsReady);

        public bool CanUpload => !IsBusy && ReadyCount > 0;

        public bool HasDrafts => Drafts.Count > 0;

        public bool CanAddFiles => !IsBusy;

        public string UploadButtonText => UiTextFormatter.Format(UiText.UploadReadyFormat, ReadyCount);

        public string Summary => UiTextFormatter.Format(
            UiText.UploadSummaryFormat,
            UiTextFormatter.Count(Drafts.Count, UiText.UploadFileCountSingularFormat, UiText.UploadFileCountFormat),
            ReadyCount,
            Drafts.Count(draft => draft.Stage == UploadStage.Error || draft.IsEditable && !draft.IsReady),
            Drafts.Count(draft => draft.Stage == UploadStage.Processing));

        public UploadDraftViewModel Add(UploadAsset audio)
        {
            if (IsBusy)
                throw new UserMessageException(UiText.WaitForUploadToFinish);

            var draft = new UploadDraftViewModel(audio);
            draft.PropertyChanged += (_, _) => NotifySummary();

            Drafts.Add(draft);
            NotifySummary();

            return draft;
        }

        public void Remove(UploadDraftViewModel draft)
        {
            if (!IsBusy && draft.Stage != UploadStage.Processing)
            {
                Drafts.Remove(draft);
                NotifySummary();
            }
        }

        public async Task UploadReadyAsync(CancellationToken cancellationToken)
        {
            if (!CanUpload)
                return;

            IsBusy = true;

            try
            {
                foreach (var reviewed in Drafts.Where(draft => draft.IsReady).Select(CaptureReviewed).ToArray())
                {
                    if (!await TryUploadAsync(reviewed, cancellationToken))
                        break;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        static ReviewedDraft CaptureReviewed(UploadDraftViewModel draft) => new ReviewedDraft(
            draft,
            draft.Title.Trim(),
            draft.Tags.ToArray(),
            draft.IsExplicit,
            draft.Cover ?? throw new InvalidOperationException("A ready draft has no cover."));

        async Task<bool> TryUploadAsync(ReviewedDraft reviewed, CancellationToken cancellationToken)
        {
            var draft = reviewed.Draft;
            draft.Stage = UploadStage.Processing;

            try
            {
                draft.Error = await UploadAsync(reviewed, cancellationToken);
            }
            catch (Exception exception)
            {
                errors.Record(exception, "Upload track");
                draft.Error = UserFacingError.Describe(exception);
            }

            draft.Stage = draft.Error == null ? UploadStage.Uploaded : UploadStage.Error;

            return draft.Error == null;
        }

        async Task<string?> UploadAsync(ReviewedDraft reviewed, CancellationToken cancellationToken)
        {
            var audio = reviewed.Draft.Audio;
            var cover = reviewed.Cover;
            await using var audioStream = await audio.OpenRead();
            await using var coverStream = await cover.OpenRead();

            return await uploader.UploadAsync(
                new TrackUploadRequest(
                    reviewed.Title,
                    reviewed.Tags,
                    reviewed.IsExplicit,
                    cover.FileType,
                    cover.ContentType,
                    cover.SizeBytes,
                    coverStream,
                    audio.FileType,
                    audio.ContentType,
                    audio.SizeBytes,
                    audioStream),
                cancellationToken);
        }

        void NotifySummary()
        {
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(ReadyCount));
            OnPropertyChanged(nameof(CanUpload));
            OnPropertyChanged(nameof(HasDrafts));
            OnPropertyChanged(nameof(CanAddFiles));
            OnPropertyChanged(nameof(UploadButtonText));
        }

        sealed record ReviewedDraft(
            UploadDraftViewModel Draft,
            string Title,
            IReadOnlyList<string> Tags,
            bool IsExplicit,
            UploadAsset Cover);
    }
}
