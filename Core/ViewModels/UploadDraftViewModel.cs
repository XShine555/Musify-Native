using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class UploadDraftViewModel(UploadAsset audio) : ObservableObject
    {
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
            : UiText.NoGenres;

        public string DisplayTitle => HasNoTitle ? UiText.EnterSongTitle : Title;

        public bool IsRemovable => IsEditable || HasFailed;

        public bool IsEditable => Stage == UploadStage.Draft;

        public bool HasFailed => Stage == UploadStage.Error;

        public bool IsReady =>
            IsEditable
            && !string.IsNullOrWhiteSpace(Title)
            && Title.Length <= 200
            && Cover != null
            && Tags.Count > 0;

        public string Status => Stage == UploadStage.Draft ? DraftStatus : StageStatus;

        string DraftStatus =>
            string.IsNullOrWhiteSpace(Title)
                ? "Missing title"
                : Cover == null
                    ? "Missing cover"
                    : Tags.Count == 0
                        ? "Missing genres"
                        : "Ready";

        string StageStatus => Stage switch
        {
            UploadStage.Processing => "Processing",
            UploadStage.Uploaded => "Uploaded",
            UploadStage.Error => "Error",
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
