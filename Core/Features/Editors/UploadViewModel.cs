using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Features.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Editors
{
    /// <summary>
    /// Owns one upload session: the drafts chosen on the upload page, the open draft editor, the removal
    /// confirmation and publishing. The batch is bound to the account that created it; publishing for another
    /// account is refused.
    /// </summary>
    public sealed partial class UploadViewModel : ObservableObject
    {
        UploadDraftViewModel? _pendingRemoval;

        string _errorMessage = string.Empty;

        bool _isErrorVisible;

        bool _isRemovalOpen;

        string _removalMessage = string.Empty;

        public UploadViewModel(LibraryViewModel library)
        {
            Library = library;
            var ownerId = library.CurrentAccountId;

            Batch = new UploadBatchViewModel(async request =>
            {
                if (ownerId == null || ownerId != library.CurrentAccountId)
                    return "Sign in to the account that selected these files.";

                await library.UploadTrackAsync(request, navigateToMusic: false, token: CancellationToken.None);

                return library.HasError
                    ? library.ErrorMessage
                    : ownerId != library.CurrentAccountId
                        ? "The account changed during upload."
                        : null;
            });

            Editor = new UploadDraftEditorViewModel();
            UploadCommand = new AsyncRelayCommand(UploadAsync);

            library.PropertyChanged += (_, eventArgs) =>
            {
                if (string.IsNullOrEmpty(eventArgs.PropertyName)
                    || eventArgs.PropertyName == nameof(LibraryViewModel.AccountName))
                    OnPropertyChanged(nameof(AccountName));
            };
        }

        public LibraryViewModel Library { get; }

        public UploadBatchViewModel Batch { get; }

        public UploadDraftEditorViewModel Editor { get; }

        public IAsyncRelayCommand UploadCommand { get; }

        public string AccountName => Library.AccountName;

        public string ErrorMessage
        {
            get => _errorMessage;
            private set => SetProperty(ref _errorMessage, value);
        }

        public bool IsErrorVisible
        {
            get => _isErrorVisible;
            private set => SetProperty(ref _isErrorVisible, value);
        }

        public bool IsRemovalOpen
        {
            get => _isRemovalOpen;
            set => SetProperty(ref _isRemovalOpen, value);
        }

        public string RemovalMessage
        {
            get => _removalMessage;
            private set => SetProperty(ref _removalMessage, value);
        }

        public void ShowError(string message)
        {
            ErrorMessage = message;
            IsErrorVisible = true;
        }

        /// <summary>Opens the editor for a draft that can still be edited while no upload is running.</summary>
        public bool OpenEditor(UploadDraftViewModel draft)
        {
            if (!draft.IsEditable || Batch.IsBusy)
                return false;

            Editor.Open(draft, Batch.Drafts.IndexOf(draft) + 1, Batch.Drafts.Count);

            return true;
        }

        public void RequestRemoval(UploadDraftViewModel draft)
        {
            if (Batch.IsBusy)
                return;

            _pendingRemoval = draft;
            RemovalMessage = $"Remove ‘{draft.Title}’ from this upload?";
            IsRemovalOpen = true;
        }

        /// <summary>Removes the pending draft and closes the editor when it was showing that draft. Returns the removed draft.</summary>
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

        async Task UploadAsync()
        {
            IsErrorVisible = false;

            await Batch.UploadReadyAsync();

            var failureMessage = Batch.Drafts.Select(draft => draft.Error).FirstOrDefault(error => error != null);

            if (failureMessage != null)
                ShowError(failureMessage);
        }
    }
}
