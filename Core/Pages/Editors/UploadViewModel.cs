using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadViewModel : ObservableObject, IDismissibleOverlay
    {
        const long MaximumAudioSizeBytes = 100L * 1024 * 1024;

        readonly GenreCatalog _genres;

        readonly IErrorReporter _errors;

        UploadDraftViewModel? _pendingRemoval;

        public UploadViewModel(
            LibraryEdits edits,
            GenreCatalog genres,
            AccountViewModel account,
            EditorNavigation editors,
            SessionState session,
            IErrorReporter errors)
        {
            _genres = genres;
            _errors = errors;
            Account = account;
            CancelCommand = editors.ReturnCommand;

            Batch = new UploadBatchViewModel(new LibraryTrackUploader(edits, session), errors);

            Editor = new UploadDraftEditorViewModel();
            LoadGenresCommand = new AsyncRelayCommand(LoadGenresAsync);
            AddFilesCommand = new AsyncRelayCommand<IFilePickerService>(
                AddFilesAsync,
                AsyncRelayCommandOptions.AllowConcurrentExecutions);
            UploadCommand = new AsyncRelayCommand(UploadAsync);
            ConfirmRemovalCommand = new RelayCommand(ConfirmRemoval);
            RequestRemovalCommand = new RelayCommand<UploadDraftViewModel?>(RequestRemoval);
        }

        public AccountViewModel Account { get; }

        public IRelayCommand CancelCommand { get; }

        public UploadBatchViewModel Batch { get; }

        public UploadDraftEditorViewModel Editor { get; }

        public IAsyncRelayCommand LoadGenresCommand { get; }

        public IAsyncRelayCommand<IFilePickerService> AddFilesCommand { get; }

        public IAsyncRelayCommand UploadCommand { get; }

        public IRelayCommand ConfirmRemovalCommand { get; }

        public IRelayCommand<UploadDraftViewModel?> RequestRemovalCommand { get; }

        [ObservableProperty]
        public partial string ErrorMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsErrorVisible { get; private set; }

        [ObservableProperty]
        public partial bool IsRemovalOpen { get; set; }

        [ObservableProperty]
        public partial string RemovalMessage { get; private set; } = string.Empty;

        public void ShowError(string message)
        {
            ErrorMessage = message;
            IsErrorVisible = true;
        }

        public bool OpenEditor(UploadDraftViewModel draft)
        {
            if (!draft.IsEditable || Batch.IsBusy)
                return false;

            Editor.Open(draft, Batch.Drafts.IndexOf(draft) + 1, Batch.Drafts.Count);

            return true;
        }

        public void RequestRemoval(UploadDraftViewModel? draft)
        {
            if (draft == null || Batch.IsBusy)
                return;

            _pendingRemoval = draft;
            RemovalMessage = UiTextFormatter.Format(UiText.RemoveDraftFromUploadFormat, draft.Title);
            IsRemovalOpen = true;
        }

        void ConfirmRemoval()
        {
            var draft = _pendingRemoval;

            if (draft == null)
                return;

            Batch.Remove(draft);
            if (ReferenceEquals(Editor.Draft, draft))
                Editor.Close();
            _pendingRemoval = null;
        }

        public bool TryDismiss()
        {
            if (IsRemovalOpen)
            {
                IsRemovalOpen = false;

                return true;
            }

            if (!Editor.IsOpen)
                return false;

            Editor.Close();

            return true;
        }

        async Task LoadGenresAsync(CancellationToken cancellationToken)
        {
            await _genres.LoadAsync(cancellationToken);
            Editor.Genres.SetOptions(_genres.Genres);
        }

        async Task AddFilesAsync(IFilePickerService? filePicker, CancellationToken cancellationToken)
        {
            if (filePicker == null || Batch.IsBusy)
                return;

            var oversizedNames = new List<string>();

            try
            {
                await foreach (var asset in filePicker.PickAudioFilesAsync(cancellationToken))
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    if (asset.SizeBytes <= MaximumAudioSizeBytes)
                    {
                        Batch.Add(asset);
                        continue;
                    }

                    oversizedNames.Add(asset.Name);
                    ShowError(UiTextFormatter.Format(
                        UiText.SongsOverSizeLimitFormat,
                        string.Join(", ", oversizedNames)));
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Choose audio files");
                ShowError(UserFacingError.Describe(exception));
            }
        }

        async Task UploadAsync(CancellationToken cancellationToken)
        {
            IsErrorVisible = false;

            await Batch.UploadReadyAsync(cancellationToken);

            var failureMessage = Batch.Drafts.Select(draft => draft.Error).FirstOrDefault(error => error != null);

            if (failureMessage != null)
                ShowError(failureMessage);
        }
    }
}
