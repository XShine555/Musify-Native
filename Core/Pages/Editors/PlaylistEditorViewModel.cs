using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class PlaylistEditorViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        string _name = string.Empty;

        UploadAsset? _coverAsset;

        bool _isSaving;

        public PlaylistEditorViewModel(LibraryViewModel library, CoAuthorEditorViewModel coAuthors)
        {
            _library = library;
            CoAuthors = coAuthors;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !IsSaving
                && (!CoAuthors.IsEnabled || CoAuthors.IsReady));
            CoAuthors.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.PropertyName == nameof(CoAuthors.IsReady))
                    SaveCommand.NotifyCanExecuteChanged();
            };
        }

        public CoAuthorEditorViewModel CoAuthors { get; }

        public IAsyncRelayCommand SaveCommand { get; }

        public string Name
        {
            get => _name;
            set
            {
                if (SetProperty(ref _name, value))
                    SaveCommand.NotifyCanExecuteChanged();
            }
        }

        [ObservableProperty]
        public partial string Description { get; set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsPublic))]
        public partial PlaylistVisibility Visibility { get; set; } = PlaylistVisibility.Private;

        public bool IsPublic
        {
            get => Visibility == PlaylistVisibility.Public;
            set => Visibility = value ? PlaylistVisibility.Public : PlaylistVisibility.Private;
        }

        public bool IsEditing => _library.SelectedCollection?.Playlist != null;

        public string DialogTitle => IsEditing ? UiText.EditPlaylist : UiText.CreatePlaylist;

        public string SaveLabel => IsEditing ? UiText.SaveChanges : UiText.CreatePlaylist;

        public UploadAsset? CoverAsset
        {
            get => _coverAsset;
            private set
            {
                if (!SetProperty(ref _coverAsset, value))
                    return;

                OnPropertyChanged(nameof(ShowExistingCover));
                OnPropertyChanged(nameof(ShowCoverHint));
            }
        }

        public bool ShowExistingCover => IsEditing && CoverAsset == null;

        public bool ShowCoverHint => !IsEditing && CoverAsset == null;

        public bool IsSaving
        {
            get => _isSaving;
            private set
            {
                if (SetProperty(ref _isSaving, value))
                    SaveCommand.NotifyCanExecuteChanged();
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
        public partial string ValidationMessage { get; private set; } = string.Empty;

        public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

        public void ResetForCreation()
        {
            CoAuthors.Reset(CoAuthorResource.Playlist, null, null, isEnabled: false);
            Name = Description = string.Empty;
            Visibility = PlaylistVisibility.Private;
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void LoadPlaylist(Playlist playlist)
        {
            CoAuthors.Reset(CoAuthorResource.Playlist, playlist.Id, _library.CurrentAccountId,
                isEnabled: playlist.Role == ResourceRole.Owner);
            Name = playlist.Name;
            Description = playlist.Description ?? string.Empty;
            Visibility = playlist.Visibility == PlaylistVisibility.Public
                ? PlaylistVisibility.Public
                : PlaylistVisibility.Private;
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        async Task SaveAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                ValidationMessage = UiText.EnterAPlaylistName;
                return;
            }

            if (_library.IsLoading)
                return;

            ValidationMessage = string.Empty;

            var name = Name.Trim();
            var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
            IsSaving = true;
            try
            {
                var playlist = _library.SelectedCollection?.Playlist;
                var outcome = playlist == null
                    ? await CreateAsync(name, description, cancellationToken)
                    : await ChangeAsync(playlist, name, description, cancellationToken);

                if (outcome.Error != null)
                    ValidationMessage = UserFacingError.Describe(outcome.Error);
            }
            catch (Exception exception)
            {
                _library.RecordFailure(exception, "Save playlist");
                ValidationMessage = UiTextFormatter.Format(
                    UiText.UnableToSavePlaylistFormat,
                    UserFacingError.Describe(exception));
            }
            finally
            {
                IsSaving = false;
            }
        }

        async Task<OperationOutcome> CreateAsync(string name, string? description, CancellationToken cancellationToken)
        {
            if (CoverAsset == null)
                return await _library.Edits.CreatePlaylistAsync(
                    new PlaylistWriteRequest(name, description, Visibility, null),
                    cancellationToken);

            var (picture, stream) = await OpenCoverAsync(CoverAsset);
            await using var content = stream;

            return await _library.Edits.CreatePlaylistWithCoverAsync(
                name,
                description,
                Visibility,
                picture,
                content,
                cancellationToken);
        }

        async Task<OperationOutcome> ChangeAsync(
            Playlist playlist,
            string name,
            string? description,
            CancellationToken cancellationToken)
        {
            await CoAuthors.SaveAsync(cancellationToken);

            var request = new ChangePlaylistRequest(name, description, Visibility);
            if (CoverAsset == null)
                return await _library.Edits.ChangePlaylistAsync(playlist.Id, request, cancellationToken);

            var (picture, stream) = await OpenCoverAsync(CoverAsset);
            await using var content = stream;

            return await _library.Edits.ChangePlaylistWithCoverAsync(
                playlist.Id,
                request,
                picture,
                content,
                cancellationToken);
        }

        internal static async Task<(PictureUploadRequest Request, Stream Content)> OpenCoverAsync(UploadAsset asset)
        {
            if (asset.SizeBytes <= 0)
                throw new UserMessageException(UiText.CoverImageHasNoReadableContent);

            var request = new PictureUploadRequest(asset.FileType, asset.ContentType, asset.SizeBytes);
            return (request, await asset.OpenRead());
        }
    }
}
