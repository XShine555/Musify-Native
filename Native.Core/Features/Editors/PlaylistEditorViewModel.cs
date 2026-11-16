using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Library;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors;

public sealed partial class PlaylistEditorViewModel : ObservableObject
{
    private readonly LibraryViewModel _library;
    private string _visibility = "Private";
    private string _name = string.Empty;
    private string _description = string.Empty;

    public PlaylistEditorViewModel(LibraryViewModel library)
    {
        _library = library;
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !IsSaving);
    }

    public IAsyncRelayCommand SaveCommand { get; }

    public string Name
    {
        get => _name;
        set { if (SetProperty(ref _name, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    public string Description { get => _description; set => SetProperty(ref _description, value); }

    public string Visibility
    {
        get => _visibility;
        set { if (SetProperty(ref _visibility, value)) OnPropertyChanged(nameof(IsPublic)); }
    }

    public bool IsPublic { get => Visibility == "Public"; set => Visibility = value ? "Public" : "Private"; }

    public bool IsEditing => _library.SelectedCollection?.Playlist is not null;

    public UploadAsset? CoverAsset { get; private set; }

    private bool _isSaving;
    public bool IsSaving
    {
        get => _isSaving;
        private set { if (SetProperty(ref _isSaving, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    private string _validationMessage = string.Empty;
    public string ValidationMessage { get => _validationMessage; private set => SetProperty(ref _validationMessage, value); }

    public void ResetForCreation()
    {
        Name = Description = string.Empty;
        Visibility = "Private";
        CoverAsset = null;
        ValidationMessage = string.Empty;
    }

    public void LoadPlaylist(Playlist playlist)
    {
        Name = playlist.Name;
        Description = playlist.Description ?? string.Empty;
        Visibility = playlist.Visibility;
        CoverAsset = null;
        ValidationMessage = string.Empty;
    }

    public void SetCover(UploadAsset? asset) => CoverAsset = asset;

    public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

    public void ClearValidation() => ValidationMessage = string.Empty;

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            ValidationMessage = "Enter a playlist name.";
            return;
        }

        if (_library.IsLoading) return;

        ValidationMessage = string.Empty;
        var name = Name.Trim();
        var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        IsSaving = true;
        try
        {
            if (_library.SelectedCollection?.Playlist is { } playlist)
            {
                var request = new PlaylistUpdateRequest(name, description, null, Visibility);
                if (CoverAsset is null)
                {
                    await _library.UpdatePlaylistAsync(playlist.Id, request);
                }
                else
                {
                    var (picture, stream) = await OpenCoverAsync(CoverAsset);
                    await using var content = stream;
                    await _library.UpdatePlaylistWithCoverAsync(playlist.Id, request, picture, content);
                }
            }
            else if (CoverAsset is null)
            {
                await _library.CreatePlaylistAsync(new PlaylistWriteRequest(name, description, Visibility, null));
            }
            else
            {
                var (coverRequest, coverStream) = await OpenCoverAsync(CoverAsset);
                await using var content = coverStream;
                await _library.CreatePlaylistWithCoverAsync(name, description, Visibility, coverRequest, content);
            }

            if (_library.HasError) ValidationMessage = _library.ErrorMessage;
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
