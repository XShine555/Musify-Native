using CommunityToolkit.Mvvm.ComponentModel;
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

        string _stage = "Draft";

        string? _error;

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
            && Cover != null
            && Tags.Count > 0;

        public string Status =>
            Stage != "Draft"
                ? Stage
                : string.IsNullOrWhiteSpace(Title)
                    ? "Missing title"
                    : Cover == null
                        ? "Missing cover"
                        : Tags.Count == 0
                            ? "Missing genres"
                            : "Ready";

        void NotifyStatus()
        {
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(IsEditable));
        }
    }
}
