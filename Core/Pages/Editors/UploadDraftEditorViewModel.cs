using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadDraftEditorViewModel : ObservableObject
    {
        public UploadDraftEditorViewModel()
        {
            CloseCommand = new RelayCommand(Close);
        }

        public event Action? Closed;

        public IRelayCommand CloseCommand { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsOpen))]
        public partial UploadDraftViewModel? Draft { get; private set; }

        public bool IsOpen => Draft != null;

        [ObservableProperty]
        public partial string Title { get; set; } = string.Empty;

        [ObservableProperty]
        public partial IReadOnlyList<string> Tags { get; set; } = [];

        [ObservableProperty]
        public partial bool IsExplicit { get; set; }

        [ObservableProperty]
        public partial UploadAsset? CoverAsset { get; private set; }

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
            Closed?.Invoke();
        }
    }
}
