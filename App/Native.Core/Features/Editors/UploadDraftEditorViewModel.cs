using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Models.Uploads;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors
{
    /// <summary>
    /// The details panel for one upload draft: title, genres, explicit flag and a pending cover.
    /// Values reach the draft only through <see cref="TrySave"/>; <see cref="Close"/> discards them.
    /// </summary>
    public sealed partial class UploadDraftEditorViewModel : ObservableObject
    {
        private UploadDraftViewModel? _draft;

        private string _title = string.Empty;

        private IReadOnlyList<string> _tags = [];

        private bool _isExplicit;

        private UploadAsset? _coverAsset;

        private string _fileCountText = string.Empty;

        private string _validationMessage = string.Empty;

        public UploadDraftEditorViewModel()
        {
            CloseCommand = new RelayCommand(Close);
        }

        /// <summary>Raised after the panel closes, so the view can release its cover preview.</summary>
        public event Action? Closed;

        public IRelayCommand CloseCommand { get; }

        public UploadDraftViewModel? Draft
        {
            get => _draft;
            private set
            {
                if (SetProperty(ref _draft, value))
                    OnPropertyChanged(nameof(IsOpen));
            }
        }

        public bool IsOpen => Draft is not null;

        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        public IReadOnlyList<string> Tags
        {
            get => _tags;
            set => SetProperty(ref _tags, value);
        }

        public bool IsExplicit
        {
            get => _isExplicit;
            set => SetProperty(ref _isExplicit, value);
        }

        public UploadAsset? CoverAsset
        {
            get => _coverAsset;
            private set => SetProperty(ref _coverAsset, value);
        }

        public string FileCountText
        {
            get => _fileCountText;
            private set => SetProperty(ref _fileCountText, value);
        }

        public string ValidationMessage
        {
            get => _validationMessage;
            private set
            {
                if (SetProperty(ref _validationMessage, value))
                    OnPropertyChanged(nameof(HasValidationMessage));
            }
        }

        public bool HasValidationMessage => ValidationMessage.Length > 0;

        public void Open(UploadDraftViewModel draft, int position, int count)
        {
            Draft = draft;
            Title = draft.Title;
            IsExplicit = draft.IsExplicit;
            Tags = draft.Tags;
            CoverAsset = null;
            FileCountText = $"File {position} of {count}";
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset asset) => CoverAsset = asset;

        public void ShowValidation(string message) => ValidationMessage = message;

        /// <summary>Applies the edited values to the draft. Returns false, with a message, when the title is blank.</summary>
        public bool TrySave()
        {
            if (Draft is not { } draft)
                return false;
            if (string.IsNullOrWhiteSpace(Title))
            {
                ValidationMessage = "Enter a song title.";
                return false;
            }

            draft.Title = Title.Trim();
            draft.Tags = Tags;
            draft.IsExplicit = IsExplicit;
            if (CoverAsset is not null)
                draft.Cover = CoverAsset;

            return true;
        }

        public void Close()
        {
            Draft = null;
            CoverAsset = null;
            ValidationMessage = string.Empty;
            Closed?.Invoke();
        }
    }
}
