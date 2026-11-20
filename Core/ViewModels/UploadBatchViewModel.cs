using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.ViewModels
{
    public sealed class UploadBatchViewModel(
        Func<TrackUploadRequest, CancellationToken, Task<string?>> upload) : ObservableObject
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

        public string UploadButtonText => $"Upload {ReadyCount} ready";

        public string Summary => $"{Drafts.Count} {(Drafts.Count == 1 ? "file" : "files")} · {ReadyCount} ready · {Drafts.Count(draft => draft.Stage == UploadStage.Error || draft.IsEditable && !draft.IsReady)} to fix · {Drafts.Count(draft => draft.Stage == UploadStage.Processing)} processing";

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
                var pending = Drafts
                    .Where(draft => draft.IsReady)
                    .Select(draft => (
                        Draft: draft,
                        Title: draft.Title.Trim(),
                        Tags: (IReadOnlyList<string>)draft.Tags.ToArray(),
                        draft.IsExplicit,
                        draft.Cover))
                    .ToArray();

                foreach (var item in pending)
                {
                    var draft = item.Draft;
                    var cover = item.Cover;
                    if (cover == null)
                        continue;

                    draft.Stage = UploadStage.Processing;

                    try
                    {
                        await using var audioStream = await draft.Audio.OpenRead();
                        await using var coverStream = await cover.OpenRead();

                        var failure = await upload(
                            new TrackUploadRequest(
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
                                audioStream),
                            cancellationToken);

                        draft.Error = failure;
                        draft.Stage = failure == null ? UploadStage.Uploaded : UploadStage.Error;
                        if (failure != null)
                            break;
                    }
                    catch (Exception exception)
                    {
                        draft.Error = exception.Message;
                        draft.Stage = UploadStage.Error;
                        break;
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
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
    }
}
