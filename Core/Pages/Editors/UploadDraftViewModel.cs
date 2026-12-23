using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class UploadDraftViewModel(UploadAsset audio) : ObservableObject
    {
        public const int MaximumTitleLength = 200;

        string _title = Path.GetFileNameWithoutExtension(audio.Name);

        UploadAsset? _cover;

        IReadOnlyList<string> _tags = [];

        [ObservableProperty]
        bool _isExplicit;

        UploadStage _stage = UploadStage.Draft;

        string? _error;

        public UploadAsset Audio { get; } = audio;

        public string Title
        {
            get => _title;
            set
            {
                if (SetProperty(ref _title, value))
                {
                    OnPropertyChanged(nameof(HasNoTitle));
                    OnPropertyChanged(nameof(DisplayTitle));
                    NotifyStatus();
                }
            }
        }

        public UploadAsset? Cover
        {
            get => _cover;
            set
            {
                if (SetProperty(ref _cover, value))
                    NotifyStatus();
            }
        }

        public IReadOnlyList<string> Tags
        {
            get => _tags;
            set
            {
                if (SetProperty(ref _tags, value))
                    NotifyStatus();
            }
        }

        public UploadStage Stage
        {
            get => _stage;
            internal set
            {
                if (SetProperty(ref _stage, value))
                    NotifyStatus();
            }
        }

        public string? Error
        {
            get => _error;
            internal set => SetProperty(ref _error, value);
        }

        public bool HasNoTitle => string.IsNullOrWhiteSpace(Title);

        public string GenresText => Tags.Count > 0
            ? string.Join(", ", Tags.Select(GenreNames.DisplayName))
            : UiText.NoValue;

        public string DisplayTitle => HasNoTitle ? UiText.EnterSongTitle : Title;

        public bool IsRemovable => IsEditable || HasFailed;

        public bool IsEditable => Stage == UploadStage.Draft;

        public bool HasFailed => Stage == UploadStage.Error;

        public bool IsReady =>
            IsEditable
            && !HasNoTitle
            && Title.Length <= MaximumTitleLength
            && Cover != null
            && Tags.Count > 0;

        public string Status => Stage == UploadStage.Draft ? DraftStatus : StageStatus;

        string DraftStatus
        {
            get
            {
                if (HasNoTitle)
                    return UiText.MissingTitle;

                if (Title.Length > MaximumTitleLength)
                    return UiText.TitleTooLong;

                if (Cover == null)
                    return UiText.MissingCover;

                return Tags.Count == 0 ? UiText.MissingGenres : UiText.Ready;
            }
        }

        string StageStatus => Stage switch
        {
            UploadStage.Processing => UiText.Processing,
            UploadStage.Uploaded => UiText.Uploaded,
            UploadStage.Error => UiText.Error,
            _ => Stage.ToString()
        };

        void NotifyStatus()
        {
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(GenresText));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(IsEditable));
            OnPropertyChanged(nameof(HasFailed));
            OnPropertyChanged(nameof(IsRemovable));
        }
    }
}
