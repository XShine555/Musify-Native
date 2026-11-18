using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Models.Uploads;

namespace Native.Core.ViewModels
{
    public sealed class UploadBatchViewModel(Func<TrackUploadRequest, Task<string?>> upload) : ObservableObject
    {
        private bool _isBusy;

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

        public string UploadButtonText => $"Upload {ReadyCount} ready";

        public string Summary => $"{Drafts.Count} {(Drafts.Count == 1 ? "file" : "files")} · {ReadyCount} ready · {Drafts.Count(draft => draft.Stage == "Error" || draft.IsEditable && !draft.IsReady)} to fix · {Drafts.Count(draft => draft.Stage == "Processing")} processing";

        public UploadDraftViewModel Add(UploadAsset audio)
        {
            if (IsBusy)
                throw new InvalidOperationException("Wait for the current upload to finish.");

            var draft = new UploadDraftViewModel(audio);
            draft.PropertyChanged += (_, _) => NotifySummary();

            Drafts.Add(draft);
            NotifySummary();

            return draft;
        }

        public void Remove(UploadDraftViewModel draft)
        {
            if (!IsBusy && draft.Stage != "Processing")
            {
                Drafts.Remove(draft);
                NotifySummary();
            }
        }

        public async Task UploadReadyAsync()
        {
            if (!CanUpload)
                return;

            IsBusy = true;

            try
            {
                var pending = Drafts
                    .Where(draft => draft.IsReady)
                    .Select(draft => (
                        Draft: draft,
                        Title: draft.Title.Trim(),
                        Tags: (IReadOnlyList<string>)draft.Tags.ToArray(),
                        draft.IsExplicit,
                        Cover: draft.Cover!))
                    .ToArray();

                foreach (var item in pending)
                {
                    var draft = item.Draft;
                    draft.Stage = "Processing";

                    try
                    {
                        var cover = item.Cover;
                        await using var audioStream = await draft.Audio.OpenRead();
                        await using var coverStream = await cover.OpenRead();

                        var failure = await upload(new TrackUploadRequest(
                            item.Title,
                            item.Tags,
                            item.IsExplicit,
                            cover.FileType,
                            cover.ContentType,
                            cover.SizeBytes,
                            coverStream,
                            draft.Audio.FileType,
                            draft.Audio.ContentType,
                            draft.Audio.SizeBytes,
                            audioStream));

                        draft.Error = failure;
                        draft.Stage = failure is null ? "Uploaded" : "Error";
                        if (failure is not null)
                            break;
                    }
                    catch (Exception exception)
                    {
                        // A failed create may have reached the server; never submit it again automatically.
                        draft.Error = exception.Message;
                        draft.Stage = "Error";
                        break;
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void NotifySummary()
        {
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(ReadyCount));
            OnPropertyChanged(nameof(CanUpload));
            OnPropertyChanged(nameof(HasDrafts));
            OnPropertyChanged(nameof(CanAddFiles));
            OnPropertyChanged(nameof(UploadButtonText));
        }
    }
}
