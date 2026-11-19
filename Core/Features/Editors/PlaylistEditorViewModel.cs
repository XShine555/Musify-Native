using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Features.Library;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Editors
{
    public sealed partial class PlaylistEditorViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        PlaylistVisibility _visibility = PlaylistVisibility.Private;

        string _name = string.Empty;

        string _description = string.Empty;

        UploadAsset? _coverAsset;

        bool _isSaving;

        string _validationMessage = string.Empty;

        public PlaylistEditorViewModel(LibraryViewModel library)
        {
            _library = library;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !IsSaving);
        }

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

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value);
        }

        public PlaylistVisibility Visibility
        {
            get => _visibility;
            set
            {
                if (SetProperty(ref _visibility, value))
                    OnPropertyChanged(nameof(IsPublic));
            }
        }

        public bool IsPublic
        {
            get => Visibility == PlaylistVisibility.Public;
            set => Visibility = value ? PlaylistVisibility.Public : PlaylistVisibility.Private;
        }

        public bool IsEditing => _library.SelectedCollection?.Playlist != null;

        public string DialogTitle => IsEditing ? "Edit playlist" : "Create playlist";

        public string SaveLabel => IsEditing ? "Save changes" : "Create playlist";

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

        public string ValidationMessage
        {
            get => _validationMessage;
            private set
            {
                if (SetProperty(ref _validationMessage, value))
                    OnPropertyChanged(nameof(HasValidationMessage));
            }
        }

        public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);

        public void ResetForCreation()
        {
            Name = Description = string.Empty;
            Visibility = PlaylistVisibility.Private;
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void LoadPlaylist(Playlist playlist)
        {
            Name = playlist.Name;
            Description = playlist.Description ?? string.Empty;
            Visibility = playlist.Visibility == nameof(PlaylistVisibility.Public)
                ? PlaylistVisibility.Public
                : PlaylistVisibility.Private;
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        async Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                ValidationMessage = "Enter a playlist name.";
                return;
            }

            if (_library.IsLoading)
                return;

            ValidationMessage = string.Empty;

            var name = Name.Trim();
            var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
            var visibility = Visibility.ToString();
            IsSaving = true;
            try
            {
                var playlist = _library.SelectedCollection?.Playlist;

                if (playlist != null)
                {
                    var request = new ChangePlaylistRequest(name, description, visibility);
                    if (CoverAsset == null)
                    {
                        await _library.ChangePlaylistAsync(playlist.Id, request, token: CancellationToken.None);
                    }
                    else
                    {
                        var (picture, stream) = await OpenCoverAsync(CoverAsset);
                        await using var content = stream;
                        await _library.ChangePlaylistWithCoverAsync(
                            playlist.Id,
                            request,
                            picture,
                            content,
                            token: CancellationToken.None);
                    }
                }
                else if (CoverAsset == null)
                {
                    await _library.CreatePlaylistAsync(
                        new PlaylistWriteRequest(name, description, visibility, null),
                        token: CancellationToken.None);
                }
                else
                {
                    var (coverRequest, coverStream) = await OpenCoverAsync(CoverAsset);
                    await using var content = coverStream;
                    await _library.CreatePlaylistWithCoverAsync(
                        name,
                        description,
                        visibility,
                        coverRequest,
                        content,
                        token: CancellationToken.None);
                }

                if (_library.HasError)
                    ValidationMessage = _library.ErrorMessage;
            }
            catch (Exception exception)
            {
                ValidationMessage = $"Unable to save the playlist: {exception.Message}";
            }
            finally
            {
                IsSaving = false;
            }
        }

        internal static async Task<(PictureUploadRequest Request, Stream Content)> OpenCoverAsync(UploadAsset asset)
        {
            if (asset.SizeBytes <= 0)
                throw new InvalidDataException("The selected cover image has no readable content.");

            var request = new PictureUploadRequest(asset.FileType, asset.ContentType, asset.SizeBytes);
            return (request, await asset.OpenRead());
        }
    }
}
