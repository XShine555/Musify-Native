using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Library;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors;

public sealed partial class TrackEditorViewModel : ObservableObject
{
    private readonly LibraryViewModel _library;
    private readonly Action _closeEditor;
    private string _title = string.Empty;
    private IReadOnlyList<string> _tags = [];
    private bool _isSaving;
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
        set { if (SetProperty(ref _title, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    public IReadOnlyList<string> Tags
    {
        get => _tags;
        set { if (SetProperty(ref _tags, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    public UploadAsset? CoverAsset { get; private set; }

    public bool IsSaving
    {
        get => _isSaving;
        private set { if (SetProperty(ref _isSaving, value)) SaveCommand.NotifyCanExecuteChanged(); }
    }

    public string ValidationMessage { get => _validationMessage; private set => SetProperty(ref _validationMessage, value); }

    public bool CanSave => !string.IsNullOrWhiteSpace(Title) && Tags.Count > 0 && !IsSaving && Track is not null && !_library.IsLoading;

    public void Load(TrackViewModel track)
    {
        Track = track;
        Title = track.Title;
        Tags = track.Track.Tags;
        CoverAsset = null;
        IsSaving = false;
        ValidationMessage = string.Empty;
    }

    public void Clear()
    {
        Track = null;
        Title = string.Empty;
        Tags = [];
        CoverAsset = null;
        ValidationMessage = string.Empty;
    }

    public void SetCover(UploadAsset? asset) => CoverAsset = asset;

    public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

    public void ShowValidation(string message) => ValidationMessage = message;

    public void ClearValidation() => ValidationMessage = string.Empty;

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

        if (_library.IsLoading || IsSaving) return;

        ValidationMessage = string.Empty;
        IsSaving = true;
        try
        {
            var coverAsset = CoverAsset;
            if (coverAsset is null)
            {
                await _library.UpdateTrackAsync(track.Id, new TrackUpdateRequest(title, Tags, null));
            }
            else
            {
                if (coverAsset.SizeBytes <= 0)
                {
                    ValidationMessage = "The selected cover image has no readable content.";
                    return;
                }

                await using var content = await coverAsset.OpenRead();
                await _library.UpdateTrackWithCoverAsync(track.Id, title, Tags,
                    new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes), content);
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
