using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadViewModel : ObservableObject, IDismissibleOverlay
    {
        UploadDraftViewModel? _pendingRemoval;

        public UploadViewModel(
            LibraryEdits edits,
            GenreCatalog genres,
            AccountViewModel account,
            EditorNavigation editors,
            SessionState session,
            IErrorReporter errors)
        {
            Genres = genres;
            Account = account;
            CancelCommand = editors.ReturnCommand;

            Batch = new UploadBatchViewModel(new LibraryTrackUploader(edits, session), errors);

            Editor = new UploadDraftEditorViewModel();
            Editor.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(UploadDraftEditorViewModel.IsOpen))
                    OnPropertyChanged(nameof(HasDialog));
            };
            UploadCommand = new AsyncRelayCommand(UploadAsync);
            RequestRemovalCommand = new RelayCommand<UploadDraftViewModel?>(RequestRemoval);
        }

        public GenreCatalog Genres { get; }

        public AccountViewModel Account { get; }

        public IRelayCommand CancelCommand { get; }

        public UploadBatchViewModel Batch { get; }

        public UploadDraftEditorViewModel Editor { get; }

        public IAsyncRelayCommand UploadCommand { get; }

        public IRelayCommand<UploadDraftViewModel?> RequestRemovalCommand { get; }

        [ObservableProperty]
        public partial string ErrorMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsErrorVisible { get; private set; }

        public bool HasDialog => IsRemovalOpen || Editor.IsOpen;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDialog))]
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

        public UploadDraftViewModel? ConfirmRemoval()
        {
            var draft = _pendingRemoval;

            if (draft == null)
                return null;

            Batch.Remove(draft);
            if (ReferenceEquals(Editor.Draft, draft))
                Editor.Close();
            _pendingRemoval = null;

            return draft;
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
