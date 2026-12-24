using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class TrackEditorViewModel : ObservableObject
    {
        readonly LibraryEdits _edits;

        readonly EditorNavigation _editors;

        readonly INavigationService _navigation;

        readonly ILoadingScope _loading;

        readonly IErrorReporter _errors;

        string _title = string.Empty;

        bool _isSaving;

        public TrackEditorViewModel(
            LibraryEdits edits,
            LibraryCatalog catalog,
            GenreCatalog genres,
            CoAuthorEditorViewModel coAuthors,
            EditorNavigation editors,
            INavigationService navigation,
            SessionState session,
            ILoadingScope loading,
            IErrorReporter errors)
        {
            _edits = edits;
            _editors = editors;
            _navigation = navigation;
            _loading = loading;
            _errors = errors;
            CoAuthors = coAuthors;

            SaveCommand = new AsyncRelayCommand(SaveAsync, () => CanSave);
            EditCommand = new RelayCommand<TrackViewModel>(
                BeginEdit,
                track => track != null && session.AccountId == track.Track.OwnerUserId);
            CancelCommand = new RelayCommand(Cancel);
            LoadGenresCommand = new AsyncRelayCommand(async cancellationToken =>
            {
                await genres.LoadAsync(cancellationToken);
                Genres.SetOptions(genres.Genres);
            });

            Genres.PropertyChanged += OnGenresPropertyChanged;

            CoAuthors.PropertyChanged += OnCoAuthorsPropertyChanged;
            loading.LoadingChanged += NotifySaveStateChanged;
            catalog.Updated += EditCommand.NotifyCanExecuteChanged;
            catalog.AccountSwitched += Clear;
        }

        public IAsyncRelayCommand SaveCommand { get; }

        public IRelayCommand<TrackViewModel> EditCommand { get; }

        public IRelayCommand CancelCommand { get; }

        public IAsyncRelayCommand LoadGenresCommand { get; }

        public GenreSelectionViewModel Genres { get; } = new GenreSelectionViewModel();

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
            get => Genres.Selected;
            set => Genres.Select(value);
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowCoverPlaceholder))]
        public partial UploadAsset? CoverAsset { get; private set; }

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

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
        public partial string ValidationMessage { get; private set; } = string.Empty;

        public bool HasValidationMessage => !string.IsNullOrEmpty(ValidationMessage);

        public bool CanSave =>
            !string.IsNullOrWhiteSpace(Title)
            && Tags.Count > 0
            && !IsSaving
            && Track != null
            && (!CoAuthors.IsEnabled || CoAuthors.IsReady)
            && !_loading.IsLoading;

        void Load(TrackViewModel track)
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

        void Clear()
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

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        void BeginEdit(TrackViewModel? track)
        {
            if (track == null)
                return;

            Load(track);
            _editors.Open(NativeRoute.TrackEditor, new NavigationTarget(NativeRoute.Music));
        }

        void Cancel()
        {
            if (!IsSaving)
                _editors.ReturnCommand.Execute(null);
        }

        void OnGenresPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(GenreSelectionViewModel.Selected))
                return;

            OnPropertyChanged(nameof(Tags));
            NotifySaveStateChanged();
        }

        void OnCoAuthorsPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(CoAuthors.IsReady))
                NotifySaveStateChanged();
        }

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
                if (CoverAsset != null && CoverAsset.SizeBytes <= 0)
                {
                    ValidationMessage = UiText.CoverImageHasNoReadableContent;
                    return;
                }

                var outcome = await ChangeTrackAsync(track.Id, new ChangeTrackRequest(title, Tags), cancellationToken);
                if (!ReferenceEquals(Track, track))
                    return;

                if (outcome.Error != null)
                    ValidationMessage = UserFacingError.Describe(outcome.Error);

                if (!outcome.IsSuccess)
                    return;

                await CoAuthors.SaveAsync(cancellationToken);
                if (ReferenceEquals(Track, track))
                {
                    IsSaving = false;
                    _navigation.Navigate(NativeRoute.Music, recordHistory: false);
                }
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Save track");
                ValidationMessage = UiTextFormatter.Format(
                    UiText.UnableToSaveChangesFormat,
                    UserFacingError.Describe(exception));
            }
            finally
            {
                IsSaving = false;
            }
        }

        async Task<OperationOutcome> ChangeTrackAsync(
            Guid trackId,
            ChangeTrackRequest request,
            CancellationToken cancellationToken)
        {
            var coverAsset = CoverAsset;
            if (coverAsset == null)
                return await _edits.ChangeTrackAsync(trackId, request, cancellationToken);

            await using var content = await coverAsset.OpenRead();

            return await _edits.ChangeTrackWithCoverAsync(
                trackId,
                request,
                new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                content,
                cancellationToken);
        }
    }
}
