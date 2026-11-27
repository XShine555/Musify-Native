using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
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

            Batch = new UploadBatchViewModel(async (request, cancellationToken) =>
            {
                if (ownerId == null || ownerId != library.CurrentAccountId)
                    return "Sign in to the account that selected these files.";

                await library.UploadTrackAsync(request, navigateToMusic: false, token: cancellationToken);

                return library.HasError
                    ? library.ErrorMessage
                    : ownerId != library.CurrentAccountId
                        ? "The account changed during upload."
                        : null;
            });

            Editor = new UploadDraftEditorViewModel();
            Editor.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(UploadDraftEditorViewModel.IsOpen))
                    OnPropertyChanged(nameof(HasDialog));
            };
            UploadCommand = new AsyncRelayCommand(UploadAsync);
            RequestRemovalCommand = new RelayCommand<UploadDraftViewModel?>(RequestRemoval);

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

        public IRelayCommand<UploadDraftViewModel?> RequestRemovalCommand { get; }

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

        public bool HasDialog => IsRemovalOpen || Editor.IsOpen;

        public bool IsRemovalOpen
        {
            get => _isRemovalOpen;
            set
            {
                if (SetProperty(ref _isRemovalOpen, value))
                    OnPropertyChanged(nameof(HasDialog));
            }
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
            RemovalMessage = $"Remove ‘{draft.Title}’ from this upload?";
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
