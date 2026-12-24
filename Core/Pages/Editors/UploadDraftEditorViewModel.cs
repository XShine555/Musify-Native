using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadDraftEditorViewModel : ObservableObject
    {
        public UploadDraftEditorViewModel()
        {
            CloseCommand = new RelayCommand(Close);
            SaveCommand = new RelayCommand(Save);
        }

        public IRelayCommand CloseCommand { get; }

        public IRelayCommand SaveCommand { get; }

        public GenreSelectionViewModel Genres { get; } = new GenreSelectionViewModel();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsOpen), nameof(PreviewCover))]
        public partial UploadDraftViewModel? Draft { get; private set; }

        public bool IsOpen => Draft != null;

        [ObservableProperty]
        public partial string Title { get; set; } = string.Empty;

        public IReadOnlyList<string> Tags
        {
            get => Genres.Selected;
            set => Genres.Select(value);
        }

        [ObservableProperty]
        public partial bool IsExplicit { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PreviewCover))]
        public partial UploadAsset? CoverAsset { get; private set; }

        public UploadAsset? PreviewCover => CoverAsset ?? Draft?.Cover;

        [ObservableProperty]
        public partial string FileCountText { get; private set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
        public partial string ValidationMessage { get; private set; } = string.Empty;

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
        }

        void Save()
        {
            if (TrySave())
                Close();
        }
    }
}
