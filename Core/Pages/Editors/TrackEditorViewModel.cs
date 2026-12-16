using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class TrackEditorViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        readonly INavigationService _navigation;

        string _title = string.Empty;

        IReadOnlyList<string> _tags = [];

        bool _isSaving;

        UploadAsset? _coverAsset;

        string _validationMessage = string.Empty;

        public TrackEditorViewModel(
            LibraryViewModel library,
            INavigationService navigation,
            CoAuthorEditorViewModel coAuthors)
        {
            _library = library;
            _navigation = navigation;
            CoAuthors = coAuthors;
            CoAuthors.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(CoAuthors.IsReady))
                    NotifySaveStateChanged();
            };
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanSave);
        }

        public IAsyncRelayCommand SaveCommand { get; }

        public CoAuthorEditorViewModel CoAuthors { get; }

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

        public bool ShowCoverPlaceholder => Track?.Cover == null && CoverAsset == null;

        public bool IsExplicit => Track?.Track.IsExplicit == true;

        public string SaveLabel => IsSaving ? UiText.Saving : UiText.SaveChanges;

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
            && Track != null
            && (!CoAuthors.IsEnabled || CoAuthors.IsReady)
            && !_library.IsLoading;

        public void Load(TrackViewModel track)
        {
            Track = track;
            CoAuthors.Reset(CoAuthorResource.Track, track.Id, track.Track.OwnerUserId, isEnabled: true);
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
            CoAuthors.Reset(CoAuthorResource.Track, null, null, isEnabled: false);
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

        void NotifySaveStateChanged()
        {
            SaveCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(CanSave));
            OnPropertyChanged(nameof(SaveLabel));
        }

        void NotifyTrackChanged()
        {
            NotifySaveStateChanged();
            OnPropertyChanged(nameof(IsExplicit));
            OnPropertyChanged(nameof(ShowCoverPlaceholder));
        }

        async Task SaveAsync(CancellationToken cancellationToken)
        {
            var track = Track;

            if (track == null)
            {
                ValidationMessage = UiText.ChooseUploadedSongToEdit;
                return;
            }

            var title = Title.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                ValidationMessage = UiText.EnterASongTitle;
                return;
            }

            if (Tags.Count == 0)
            {
                ValidationMessage = UiText.SelectAtLeastOneGenre;
                return;
            }

            if (!CanSave)
                return;

            ValidationMessage = string.Empty;
            IsSaving = true;
            try
            {
                var coverAsset = CoverAsset;
                if (coverAsset == null)
                {
                    await _library.ChangeTrackAsync(
                        track.Id,
                        new ChangeTrackRequest(title, Tags),
                        cancellationToken: cancellationToken);
                }
                else
                {
                    if (coverAsset.SizeBytes <= 0)
                    {
                        ValidationMessage = UiText.CoverImageHasNoReadableContent;
                        return;
                    }

                    await using var content = await coverAsset.OpenRead();
                    await _library.ChangeTrackWithCoverAsync(
                        track.Id,
                        new ChangeTrackRequest(title, Tags),
                        new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                        content,
                        cancellationToken: cancellationToken);
                }

                if (!ReferenceEquals(Track, track))
                    return;

                if (_library.HasError)
                {
                    ValidationMessage = _library.ErrorMessage;
                    return;
                }

                await CoAuthors.SaveAsync(cancellationToken);
                if (ReferenceEquals(Track, track))
                {
                    IsSaving = false;
                    _navigation.Navigate(NativeRoute.Music, recordHistory: false);
                }
            }
            catch (Exception exception)
            {
                _library.RecordFailure(exception, "Save track");
                ValidationMessage = UiTextFormatter.Format(
                    UiText.UnableToSaveChangesFormat,
                    UserFacingError.Describe(exception));
            }
            finally
            {
                IsSaving = false;
            }
        }
    }
}
