using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Library;
using Native.Core.Models;
using Native.Core.Services;

namespace Native.Core.Features.Editors;

public sealed partial class AlbumEditorViewModel : ObservableObject
{
    private readonly LibraryViewModel _library;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private string _releaseYearText = string.Empty;
    private bool _isSaving;
    private string _validationMessage = string.Empty;

    public AlbumEditorViewModel(LibraryViewModel library)
    {
        _library = library;
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !_isSaving);
    }

    public IAsyncRelayCommand SaveCommand { get; }

    public string Title { get => _title; set => SetProperty(ref _title, value); }

    public string Description { get => _description; set => SetProperty(ref _description, value); }

    /// <summary>The release year as typed; blank means no year. Validated on save.</summary>
    public string ReleaseYearText { get => _releaseYearText; set => SetProperty(ref _releaseYearText, value); }

    public UploadAsset? CoverAsset { get; private set; }

    public bool IsSaving
    {
        get => _isSaving;
        private set { if (SetProperty(ref _isSaving, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    public string ValidationMessage { get => _validationMessage; private set => SetProperty(ref _validationMessage, value); }

    public void ResetForCreation()
    {
        Title = Description = ReleaseYearText = string.Empty;
        CoverAsset = null;
        ValidationMessage = string.Empty;
    }

    public void SetCover(UploadAsset? asset) => CoverAsset = asset;

    public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

    public void ClearValidation() => ValidationMessage = string.Empty;

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            ValidationMessage = "Enter an album title.";
            return;
        }

        if (_library.IsLoading || IsSaving) return;

        var coverAsset = CoverAsset;
        if (coverAsset is null)
        {
            ValidationMessage = "Choose a cover image to create an album.";
            return;
        }

        int? releaseYear = null;
        if (!string.IsNullOrWhiteSpace(ReleaseYearText))
        {
            if (!int.TryParse(ReleaseYearText, out var year) || year is < 1900 or > 2100)
            {
                ValidationMessage = "Enter a release year between 1900 and 2100.";
                return;
            }

            releaseYear = year;
        }

        ValidationMessage = string.Empty;
        IsSaving = true;
        try
        {
            if (coverAsset.SizeBytes <= 0)
            {
                ValidationMessage = "The selected cover image has no readable content.";
                return;
            }

            await using var content = await coverAsset.OpenRead();
            await _library.CreateAlbumWithCoverAsync(
                Title.Trim(),
                string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                releaseYear,
                new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                content);
            if (_library.HasError) ValidationMessage = _library.ErrorMessage;
        }
        catch (Exception exception)
        {
            ValidationMessage = $"Unable to create the album: {exception.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }
}
