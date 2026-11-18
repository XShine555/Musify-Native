using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Models.Uploads;

namespace Native.Core.ViewModels
{
    public sealed partial class UploadDraftViewModel(UploadAsset audio) : ObservableObject
    {
        private string _title = Path.GetFileNameWithoutExtension(audio.Name);

        private UploadAsset? _cover;

        private IReadOnlyList<string> _tags = [];

        [ObservableProperty]
        private bool _isExplicit;

        private string _stage = "Draft";

        private string? _error;

        public UploadAsset Audio { get; } = audio;

        public string Title
        {
            get => _title;
            set
            {
                if (SetProperty(ref _title, value))
                    NotifyStatus();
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

        public string Stage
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

        public bool IsEditable => Stage == "Draft";

        public bool IsReady =>
            IsEditable
            && !string.IsNullOrWhiteSpace(Title)
            && Title.Length <= 200
            && Cover is not null
            && Tags.Count > 0;

        public string Status =>
            Stage != "Draft"
                ? Stage
                : string.IsNullOrWhiteSpace(Title)
                    ? "Missing title"
                    : Cover is null
                        ? "Missing cover"
                        : Tags.Count == 0
                            ? "Missing genres"
                            : "Ready";

        private void NotifyStatus()
        {
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(IsEditable));
        }
    }
}
