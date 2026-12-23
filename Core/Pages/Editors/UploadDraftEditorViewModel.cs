using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadDraftEditorViewModel : ObservableObject
    {
        UploadDraftViewModel? _draft;

        string _title = string.Empty;

        IReadOnlyList<string> _tags = [];

        bool _isExplicit;

        UploadAsset? _coverAsset;

        string _fileCountText = string.Empty;

        string _validationMessage = string.Empty;

        public UploadDraftEditorViewModel()
        {
            CloseCommand = new RelayCommand(Close);
        }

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

        public bool IsOpen => Draft != null;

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
            FileCountText = UiTextFormatter.Format(UiText.UploadFilePositionFormat, position, count, draft.Audio.Name);
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset asset) => CoverAsset = asset;

        public void ShowValidation(string message) => ValidationMessage = message;

        public bool TrySave()
        {
            var draft = Draft;

            if (draft == null)
                return false;
            if (string.IsNullOrWhiteSpace(Title))
            {
                ValidationMessage = UiText.EnterASongTitle;
                return false;
            }

            var title = Title.Trim();
            if (title.Length > UploadDraftViewModel.MaximumTitleLength)
            {
                ValidationMessage = UiText.SongTitleLengthValidation;
                return false;
            }

            draft.Title = title;
            draft.Tags = Tags;
            draft.IsExplicit = IsExplicit;
            if (CoverAsset != null)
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
