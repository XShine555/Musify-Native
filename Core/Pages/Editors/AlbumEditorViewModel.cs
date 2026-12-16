using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class AlbumEditorViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        readonly HashSet<TrackViewModel> _observedTracks = [];

        string _title = string.Empty;

        string _description = string.Empty;

        string _releaseYearText = string.Empty;

        string _songSearchText = string.Empty;

        bool _isChoosingSongs;

        UploadAsset? _coverAsset;

        bool _isSaving;

        bool _isChangingSelection;

        string _validationMessage = string.Empty;

        public AlbumEditorViewModel(LibraryViewModel library)
        {
            _library = library;
            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !_library.IsLoading && !_isSaving);
            MobileSubmitCommand = new AsyncRelayCommand(SubmitMobileStepAsync);
            MobileBackCommand = new RelayCommand(() => SetChoosingSongs(choosing: false));
            _library.OwnedTracksChanged += RefreshSongLists;
            RefreshSongLists();
        }

        // Owned songs that are not added and match the search.
        public ObservableCollection<TrackViewModel> AvailableSongs { get; } = [];

        // Owned songs that are added to the album.
        public ObservableCollection<TrackViewModel> AddedSongs { get; } = [];

        // Owned songs that match the search, added or not.
        public ObservableCollection<TrackViewModel> MatchingSongs { get; } = [];

        public IAsyncRelayCommand SaveCommand { get; }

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

        public string ReleaseYearText
        {
            get => _releaseYearText;
            set => SetProperty(ref _releaseYearText, value);
        }

        public string SongSearchText
        {
            get => _songSearchText;
            set
            {
                if (SetProperty(ref _songSearchText, value))
                    RefreshSongLists();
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

        public string MobileHeaderTitle => IsChoosingSongs ? UiText.ChooseSongs : UiText.CreateAlbum;

        public string MobileSubmitText => IsChoosingSongs ? UiText.CreateAlbum : UiText.ChooseSongs;

        public string SelectedSongsText =>
            UiTextFormatter.Format(
                UiText.AlbumSongSelectionStepFormat,
                _library.MyTracks.Count(track => track.IsAlbumTrackSelected));

        public UploadAsset? CoverAsset
        {
            get => _coverAsset;
            private set
            {
                if (SetProperty(ref _coverAsset, value))
                    OnPropertyChanged(nameof(ShowCoverHint));
            }
        }

        public bool ShowCoverHint => CoverAsset == null;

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
            SetChoosingSongs(choosing: false);
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void NotifyLoadingChanged() => SaveCommand.NotifyCanExecuteChanged();

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        public void AddSong(TrackViewModel track) => track.IsAlbumTrackSelected = true;

        public void RemoveSong(TrackViewModel track) => track.IsAlbumTrackSelected = false;

        public void ClearSongSelection()
        {
            // The lists are rebuilt once for the whole clear instead of once per song.
            _isChangingSelection = true;
            try
            {
                foreach (var track in _library.MyTracks)
                    track.IsAlbumTrackSelected = false;
            }
            finally
            {
                _isChangingSelection = false;
            }

            RefreshSongLists();
        }

        void OnTrackPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (_isChangingSelection || eventArgs.PropertyName != nameof(TrackViewModel.IsAlbumTrackSelected))
                return;

            RefreshSongLists();
        }

        void ObserveOwnedTracks()
        {
            var owned = _library.MyTracks.ToHashSet();
            foreach (var track in _observedTracks.Where(track => !owned.Contains(track)).ToArray())
            {
                track.PropertyChanged -= OnTrackPropertyChanged;
                _observedTracks.Remove(track);
            }

            foreach (var track in owned)
            {
                if (_observedTracks.Add(track))
                    track.PropertyChanged += OnTrackPropertyChanged;
            }
        }

        void RefreshSongLists()
        {
            ObserveOwnedTracks();

            var query = SongSearchText.Trim();
            var available = new List<TrackViewModel>();
            var added = new List<TrackViewModel>();
            var matching = new List<TrackViewModel>();

            foreach (var track in _library.MyTracks)
            {
                if (track.IsAlbumTrackSelected)
                    added.Add(track);

                if (!track.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !track.ArtistName.Contains(query, StringComparison.OrdinalIgnoreCase))
                    continue;

                matching.Add(track);
                if (!track.IsAlbumTrackSelected)
                    available.Add(track);
            }

            AvailableSongs.Reconcile(available);
            AddedSongs.Reconcile(added);
            MatchingSongs.Reconcile(matching);
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        Task SubmitMobileStepAsync()
        {
            if (IsChoosingSongs)
                return SaveCommand.ExecuteAsync(null);

            SetChoosingSongs(choosing: true);

            return Task.CompletedTask;
        }

        void SetChoosingSongs(bool choosing)
        {
            IsChoosingSongs = choosing;
            OnPropertyChanged(nameof(SelectedSongsText));
        }

        void NotifyStepChanged()
        {
            OnPropertyChanged(nameof(IsDetailsStep));
            OnPropertyChanged(nameof(MobileHeaderTitle));
            OnPropertyChanged(nameof(MobileSubmitText));
        }

        async Task SaveAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(Title))
            {
                ValidationMessage = UiText.EnterAnAlbumTitle;
                return;
            }

            if (_library.IsLoading || IsSaving)
                return;

            var coverAsset = CoverAsset;
            if (coverAsset == null)
            {
                ValidationMessage = UiText.ChooseCoverImageToCreateAlbum;
                return;
            }

            int? releaseYear = null;
            if (!string.IsNullOrWhiteSpace(ReleaseYearText))
            {
                if (!int.TryParse(ReleaseYearText, out var year) || year < 1900 || year > 2100)
                {
                    ValidationMessage = UiText.ReleaseYearRangeValidation;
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
                    ValidationMessage = UiText.CoverImageHasNoReadableContent;
                    return;
                }

                await using var content = await coverAsset.OpenRead();
                await _library.CreateAlbumWithCoverAsync(
                    Title.Trim(),
                    string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                    releaseYear,
                    new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                    content,
                    cancellationToken);

                if (_library.HasError)
                    ValidationMessage = _library.ErrorMessage;
            }
            catch (Exception exception)
            {
                _library.RecordFailure(exception, "Create album");
                ValidationMessage = UiTextFormatter.Format(
                    UiText.UnableToCreateAlbumFormat,
                    UserFacingError.Describe(exception));
            }
            finally
            {
                IsSaving = false;
            }
        }
    }
}
