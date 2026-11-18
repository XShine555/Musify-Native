using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Library;
using Native.Core.Models.Uploads;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors
{
    public sealed partial class AlbumEditorViewModel : ObservableObject
    {
        private readonly LibraryViewModel _library;

        private string _title = string.Empty;

        private string _description = string.Empty;

        private string _releaseYearText = string.Empty;

        private string _songSearchText = string.Empty;

        private bool _isChoosingSongs;

        private UploadAsset? _coverAsset;

        private bool _isSaving;

        private string _validationMessage = string.Empty;

        public AlbumEditorViewModel(LibraryViewModel library)
        {
            _library = library;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !_isSaving);
            MobileSubmitCommand = new AsyncRelayCommand(SubmitMobileStepAsync);
            MobileBackCommand = new RelayCommand(() => SetChoosingSongs(false));
        }

        public IAsyncRelayCommand SaveCommand { get; }

        /// <summary>Compact layout only: moves from the details step to the song step, or saves on the song step.</summary>
        public IAsyncRelayCommand MobileSubmitCommand { get; }

        public IRelayCommand MobileBackCommand { get; }

        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value);
        }

        /// <summary>The release year as typed; blank means no year. Validated on save.</summary>
        public string ReleaseYearText
        {
            get => _releaseYearText;
            set => SetProperty(ref _releaseYearText, value);
        }

        /// <summary>Filters the available songs by title or artist. Applied to the shared track rows.</summary>
        public string SongSearchText
        {
            get => _songSearchText;
            set
            {
                if (SetProperty(ref _songSearchText, value))
                    ApplySongSearch();
            }
        }

        public bool IsChoosingSongs
        {
            get => _isChoosingSongs;
            private set
            {
                if (SetProperty(ref _isChoosingSongs, value))
                    NotifyStepChanged();
            }
        }

        public bool IsDetailsStep => !IsChoosingSongs;

        public string MobileHeaderTitle => IsChoosingSongs ? "Choose songs" : "Create album";

        public string MobileSubmitText => IsChoosingSongs ? "Create album" : "Choose songs";

        public string SelectedSongsText =>
            $"Step 2 of 2 · {_library.MyTracks.Count(track => track.IsAlbumTrackSelected)} songs selected.";

        public UploadAsset? CoverAsset
        {
            get => _coverAsset;
            private set
            {
                if (SetProperty(ref _coverAsset, value))
                    OnPropertyChanged(nameof(ShowCoverHint));
            }
        }

        public bool ShowCoverHint => CoverAsset is null;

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

        public bool HasValidationMessage => ValidationMessage.Length > 0;

        public void ResetForCreation()
        {
            Title = Description = ReleaseYearText = string.Empty;
            SongSearchText = string.Empty;
            SetChoosingSongs(false);
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        public void AddSong(TrackViewModel track)
        {
            track.IsAlbumTrackSelected = true;
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        public void RemoveSong(TrackViewModel track)
        {
            track.IsAlbumTrackSelected = false;
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        public void ClearSongSelection()
        {
            foreach (var track in _library.MyTracks)
                track.IsAlbumTrackSelected = false;
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        private void ApplySongSearch()
        {
            var query = SongSearchText.Trim();

            foreach (var track in _library.MyTracks)
            {
                track.IsFilteredOutOfAlbumSearch = !track.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !track.ArtistName.Contains(query, StringComparison.OrdinalIgnoreCase);
            }
        }

        private Task SubmitMobileStepAsync()
        {
            if (IsChoosingSongs)
                return SaveCommand.ExecuteAsync(null);

            SetChoosingSongs(true);

            return Task.CompletedTask;
        }

        private void SetChoosingSongs(bool choosing)
        {
            IsChoosingSongs = choosing;
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        private void NotifyStepChanged()
        {
            OnPropertyChanged(nameof(IsDetailsStep));
            OnPropertyChanged(nameof(MobileHeaderTitle));
            OnPropertyChanged(nameof(MobileSubmitText));
        }

        private async Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(Title))
            {
                ValidationMessage = "Enter an album title.";
                return;
            }

            if (_library.IsLoading || IsSaving)
                return;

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
                    content, selected: null, token: CancellationToken.None);

                if (_library.HasError)
                    ValidationMessage = _library.ErrorMessage;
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
}
