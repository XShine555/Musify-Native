using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Library;
using Native.Core.Models.Tracks;
using Native.Core.Models.Uploads;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors
{
    public sealed partial class TrackEditorViewModel : ObservableObject
    {
        private readonly LibraryViewModel _library;

        private readonly Action _closeEditor;

        private string _title = string.Empty;

        private IReadOnlyList<string> _tags = [];

        private bool _isSaving;

        private bool _isInlineLayout;

        private UploadAsset? _coverAsset;

        private string _validationMessage = string.Empty;

        public TrackEditorViewModel(LibraryViewModel library, Action closeEditor)
        {
            _library = library;
            _closeEditor = closeEditor;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanSave);
        }

        public IAsyncRelayCommand SaveCommand { get; }

        public TrackViewModel? Track { get; private set; }

        public string Title
        {
            get => _title;
            set
            {
                if (SetProperty(ref _title, value))
                    NotifySaveStateChanged();
            }
        }

        public IReadOnlyList<string> Tags
        {
            get => _tags;
            set
            {
                if (SetProperty(ref _tags, value))
                    NotifySaveStateChanged();
            }
        }

        public UploadAsset? CoverAsset
        {
            get => _coverAsset;
            private set
            {
                if (SetProperty(ref _coverAsset, value))
                    OnPropertyChanged(nameof(ShowCoverPlaceholder));
            }
        }

        /// <summary>The compact editor's placeholder shows only when the song has no cover and none was picked.</summary>
        public bool ShowCoverPlaceholder => string.IsNullOrWhiteSpace(Track?.CoverUrl) && CoverAsset is null;

        public bool IsExplicit => Track?.Track.IsExplicit == true;

        public string SongPositionText => Track is { } track
            ? $"Song {_library.MyTracks.IndexOf(track) + 1} of {_library.MyTracks.Count}"
            : string.Empty;

        /// <summary>Set by the view: the inline desktop editor labels its save action "Save" instead of "Save changes".</summary>
        public bool IsInlineLayout
        {
            get => _isInlineLayout;
            set
            {
                if (SetProperty(ref _isInlineLayout, value))
                    OnPropertyChanged(nameof(SaveLabel));
            }
        }

        public string SaveLabel => IsSaving ? "Saving..." : IsInlineLayout ? "Save" : "Save changes";

        public bool IsSaving
        {
            get => _isSaving;
            private set
            {
                if (SetProperty(ref _isSaving, value))
                    NotifySaveStateChanged();
            }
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

        public bool HasValidationMessage => !string.IsNullOrEmpty(ValidationMessage);

        public bool CanSave =>
            !string.IsNullOrWhiteSpace(Title)
            && Tags.Count > 0
            && !IsSaving
            && Track is not null
            && !_library.IsLoading;

        public void Load(TrackViewModel track)
        {
            Track = track;
            Title = track.Title;
            Tags = track.Track.Tags;
            CoverAsset = null;
            IsSaving = false;
            ValidationMessage = string.Empty;
            NotifyTrackChanged();
        }

        public void Clear()
        {
            Track = null;
            Title = string.Empty;
            Tags = [];
            CoverAsset = null;
            ValidationMessage = string.Empty;
            NotifyTrackChanged();
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void NotifyLoadingChanged() => NotifySaveStateChanged();

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        private void NotifySaveStateChanged()
        {
            SaveCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(CanSave));
            OnPropertyChanged(nameof(SaveLabel));
        }

        private void NotifyTrackChanged()
        {
            NotifySaveStateChanged();
            OnPropertyChanged(nameof(IsExplicit));
            OnPropertyChanged(nameof(SongPositionText));
            OnPropertyChanged(nameof(ShowCoverPlaceholder));
        }

        private async Task SaveAsync()
        {
            if (Track is not { } track)
            {
                ValidationMessage = "Choose one of your uploaded songs to edit.";
                return;
            }

            var title = Title.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                ValidationMessage = "Enter a song title.";
                return;
            }

            if (Tags.Count == 0)
            {
                ValidationMessage = "Select at least one genre.";
                return;
            }

            if (_library.IsLoading || IsSaving)
                return;

            ValidationMessage = string.Empty;
            IsSaving = true;
            try
            {
                var coverAsset = CoverAsset;
                if (coverAsset is null)
                {
                    await _library.ChangeTrackAsync(
                        track.Id,
                        new ChangeTrackRequest(title, Tags),
                        token: CancellationToken.None);
                }
                else
                {
                    if (coverAsset.SizeBytes <= 0)
                    {
                        ValidationMessage = "The selected cover image has no readable content.";
                        return;
                    }

                    await using var content = await coverAsset.OpenRead();
                    await _library.ChangeTrackWithCoverAsync(
                        track.Id,
                        new ChangeTrackRequest(title, Tags),
                        new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                        content,
                        token: CancellationToken.None);
                }

                if (_library.HasError)
                {
                    ValidationMessage = _library.ErrorMessage;
                    return;
                }

                _closeEditor();
            }
            catch (Exception exception)
            {
                ValidationMessage = $"Unable to save changes: {exception.Message}";
            }
            finally
            {
                IsSaving = false;
            }
        }
    }
}
