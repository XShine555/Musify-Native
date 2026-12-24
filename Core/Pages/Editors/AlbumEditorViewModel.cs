using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class AlbumEditorViewModel : ObservableObject
    {
        readonly LibraryEdits _edits;

        readonly LibraryCatalog _catalog;

        readonly CollectionBrowser _browser;

        readonly EditorNavigation _editors;

        readonly ILoadingScope _loading;

        readonly IErrorReporter _errors;

        readonly HashSet<TrackViewModel> _observedTracks = [];

        string _songSearchText = string.Empty;

        bool _isChoosingSongs;

        bool _isSaving;

        bool _isChangingSelection;

        public AlbumEditorViewModel(
            LibraryEdits edits,
            LibraryCatalog catalog,
            CollectionBrowser browser,
            EditorNavigation editors,
            ILoadingScope loading,
            IErrorReporter errors)
        {
            _edits = edits;
            _catalog = catalog;
            _browser = browser;
            _editors = editors;
            _loading = loading;
            _errors = errors;

            SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsLoading && !_isSaving);
            CreateCommand = new RelayCommand(BeginCreation);
            CancelCommand = new RelayCommand(Cancel);
            LoadSongsCommand = new AsyncRelayCommand(_catalog.LoadAllOwnedTracksAsync);
            MobileSubmitCommand = new AsyncRelayCommand(SubmitMobileStepAsync);
            MobileBackCommand = new RelayCommand(() => SetChoosingSongs(choosing: false));

            _loading.LoadingChanged += NotifyLoadingChanged;
            _catalog.OwnedTracksChanged += RefreshSongLists;
            _catalog.AccountSwitched += Clear;
            _edits.AlbumCreated += ClearSongSelection;
            _edits.AlbumCompleted += ResetForCreation;
            RefreshSongLists();
        }

        public ObservableCollection<TrackViewModel> AvailableSongs { get; } = [];

        public ObservableCollection<TrackViewModel> AddedSongs { get; } = [];

        public ObservableCollection<TrackViewModel> MatchingSongs { get; } = [];

        public PendingLoad ContentLoad => _catalog.ContentLoad;

        public bool IsLoading => _loading.IsLoading;

        public IAsyncRelayCommand LoadSongsCommand { get; }

        public IAsyncRelayCommand SaveCommand { get; }

        public IRelayCommand CreateCommand { get; }

        public IRelayCommand CancelCommand { get; }

        public IAsyncRelayCommand MobileSubmitCommand { get; }

        public IRelayCommand MobileBackCommand { get; }

        [ObservableProperty]
        public partial string Title { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string Description { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string ReleaseYearText { get; set; } = string.Empty;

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
                _catalog.MyTracks.Count(track => track.IsAlbumTrackSelected));

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowCoverHint))]
        public partial UploadAsset? CoverAsset { get; private set; }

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

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
        public partial string ValidationMessage { get; private set; } = string.Empty;

        public bool HasValidationMessage => ValidationMessage.Length > 0;

        void ResetForCreation()
        {
            Title = Description = ReleaseYearText = string.Empty;
            SongSearchText = string.Empty;
            SetChoosingSongs(choosing: false);
            CoverAsset = null;
            ValidationMessage = string.Empty;
        }

        public void SetCover(UploadAsset? asset) => CoverAsset = asset;

        public void ShowValidation(string message) => ValidationMessage = message;

        public void ClearValidation() => ValidationMessage = string.Empty;

        public void AddSong(TrackViewModel track) => track.IsAlbumTrackSelected = true;

        public void RemoveSong(TrackViewModel track) => track.IsAlbumTrackSelected = false;

        void ClearSongSelection()
        {
            _isChangingSelection = true;
            try
            {
                foreach (var track in _catalog.MyTracks)
                    track.IsAlbumTrackSelected = false;
            }
            finally
            {
                _isChangingSelection = false;
            }

            RefreshSongLists();
        }

        void BeginCreation()
        {
            _browser.Select(null);
            _edits.ResetAlbumCreation();
            Clear();
            _editors.Open(NativeRoute.AlbumEditor, new NavigationTarget(NativeRoute.Albums));
        }

        void Cancel()
        {
            Clear();
            _editors.ReturnCommand.Execute(null);
        }

        void Clear()
        {
            ResetForCreation();
            ClearSongSelection();
        }

        void NotifyLoadingChanged()
        {
            OnPropertyChanged(nameof(IsLoading));
            SaveCommand.NotifyCanExecuteChanged();
        }

        void OnTrackPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (_isChangingSelection || eventArgs.PropertyName != nameof(TrackViewModel.IsAlbumTrackSelected))
                return;

            RefreshSongLists();
        }

        void ObserveOwnedTracks()
        {
            var owned = _catalog.MyTracks.ToHashSet();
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

            foreach (var track in _catalog.MyTracks)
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

            if (IsLoading || IsSaving)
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
                var outcome = await _edits.CreateAlbumWithCoverAsync(
                    Title.Trim(),
                    string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                    releaseYear,
                    new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                    content,
                    cancellationToken);

                if (outcome.Error != null)
                    ValidationMessage = UserFacingError.Describe(outcome.Error);
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Create album");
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
