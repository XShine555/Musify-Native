using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Collections
{
    public sealed partial class CollectionDetailViewModel : ObservableObject, IDismissibleOverlay
    {
        readonly CollectionBrowser _browser;

        readonly LibraryCatalog _catalog;

        readonly LibraryEdits _edits;

        readonly PlaylistAccess _access;

        readonly ILoadingScope _loading;

        readonly SearchDebouncer _searchDebouncer;

        CollectionViewModel? _collection;

        Guid? _playlistPendingDelete;

        bool _isActive;

        string _searchText = string.Empty;

        public CollectionDetailViewModel(
            CollectionBrowser browser,
            LibraryCatalog catalog,
            LibraryEdits edits,
            PlaylistAccess access,
            PlaylistEditorViewModel playlistEditor,
            SearchDebouncerFactory debouncers,
            ILoadingScope loading,
            SearchViewModel search)
        {
            _browser = browser;
            _catalog = catalog;
            _edits = edits;
            _access = access;
            _loading = loading;
            _searchDebouncer = debouncers.Create(SearchDebouncer.SearchDelay, RefreshTracks);
            ExploreTracks = search.Tracks;
            EditPlaylistCommand = playlistEditor.EditCommand;
            RequestDeletePlaylistCommand = new RelayCommand(RequestDeletePlaylist);
            ConfirmDeletePlaylistCommand = new AsyncRelayCommand(ConfirmDeletePlaylistAsync);
            LeavePlaylistCommand = new AsyncRelayCommand(LeavePlaylistAsync);
            AddTrackCommand = new AsyncRelayCommand<TrackViewModel>(AddTrackAsync, _ => CanManagePlaylist);
            RemoveTrackCommand = new AsyncRelayCommand<TrackViewModel>(RemoveTrackAsync, _ => CanManagePlaylist);
        }

        public CollectionViewModel? SelectedCollection => _browser.Selected;

        public bool CanManagePlaylist => _access.CanManageSelected;

        public bool CanDeletePlaylist => _access.CanDeleteSelected;

        public bool CanLeavePlaylist => _access.CanLeaveSelected;

        public ObservableCollection<TrackViewModel> ExploreTracks { get; }

        public IRelayCommand<CollectionViewModel> EditPlaylistCommand { get; }

        public IRelayCommand RequestDeletePlaylistCommand { get; }

        public IAsyncRelayCommand ConfirmDeletePlaylistCommand { get; }

        public IAsyncRelayCommand LeavePlaylistCommand { get; }

        public IAsyncRelayCommand<TrackViewModel> AddTrackCommand { get; }

        public IAsyncRelayCommand<TrackViewModel> RemoveTrackCommand { get; }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public CollectionViewModel? Collection => _collection;

        public bool HasCollection => _collection != null;

        public bool HasTracks => _collection?.Tracks.Count > 0;

        public bool IsPending => _collection != null && _collection.TracksLoad.IsPending;

        public bool ShowContent => !IsPending;

        public bool ShowControls => HasCollection && !IsPending;

        public bool ShowEmptyState => HasCollection && !HasTracks && !IsPending;

        public bool ShowDescription =>
            !string.IsNullOrWhiteSpace(_collection?.Subtitle)
            || (_collection?.IsPlaylist == true && CanManagePlaylist);

        public bool ShowDescriptionAfterEdit =>
            !string.IsNullOrWhiteSpace(_collection?.Playlist?.Description)
            || CanEditMetadata;

        public string SearchPlaceholder => _collection?.IsMix == true ? UiText.SearchThisMix : UiText.SearchThisPlaylist;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    _searchDebouncer.Request();
            }
        }

        [ObservableProperty]
        public partial string TrackCountText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string DurationText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string DescriptionText { get; private set; } = string.Empty;

        public bool CanEditMetadata =>
            CanManagePlaylist
            && !_loading.IsLoading
            && _collection?.Playlist != null;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMetadataValidation))]
        public partial string MetadataValidationMessage { get; private set; } = string.Empty;

        public bool HasMetadataValidation => MetadataValidationMessage.Length > 0;

        [ObservableProperty]
        public partial string DeleteConfirmationMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsDeleteConfirmationOpen { get; set; }

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            _browser.PropertyChanged += OnBrowserPropertyChanged;
            _browser.TracksChanged += OnCollectionTracksChanged;
            _access.PropertyChanged += OnAccessPropertyChanged;
            _catalog.Updated += NotifyTrackCommandsChanged;

            NotifySelectionChanged();
        }

        public void Deactivate()
        {
            if (!_isActive)
                return;

            _isActive = false;
            _browser.PropertyChanged -= OnBrowserPropertyChanged;
            _browser.TracksChanged -= OnCollectionTracksChanged;
            _access.PropertyChanged -= OnAccessPropertyChanged;
            _catalog.Updated -= NotifyTrackCommandsChanged;
            _searchDebouncer.Cancel();

            SetCollection(null);
        }

        public string? BeginMetadataEdit(CollectionMetadataField field)
        {
            var playlist = _collection?.Playlist;

            if (!CanEditMetadata || playlist == null)
                return null;

            MetadataValidationMessage = string.Empty;

            return IsTitle(field) ? playlist.Name : playlist.Description ?? string.Empty;
        }

        public async Task<MetadataSaveOutcome> SaveMetadataAsync(CollectionMetadataField field, string value,
            CancellationToken cancellationToken)
        {
            var playlist = _collection?.Playlist;

            if (!CanEditMetadata || playlist == null)
                return MetadataSaveOutcome.NotEditable;

            var isTitle = IsTitle(field);
            var original = isTitle ? playlist.Name : playlist.Description ?? string.Empty;
            if (string.Equals(value, original, StringComparison.Ordinal))
            {
                if (!isTitle)
                    DescriptionText = ToDescriptionText(value);
                return MetadataSaveOutcome.Unchanged;
            }

            var validation = isTitle && (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 50)
                ? UiText.PlaylistNameLengthValidation
                : !isTitle && value.Length > 256 ? UiText.DescriptionLengthValidation
                    : string.Empty;
            MetadataValidationMessage = validation;
            if (validation.Length > 0)
                return MetadataSaveOutcome.ValidationFailed;

            var description = isTitle ? playlist.Description : string.IsNullOrWhiteSpace(value) ? null : value;
            var outcome = await _edits.ChangePlaylistAsync(
                playlist.Id,
                new ChangePlaylistRequest(isTitle ? value : playlist.Name, description, playlist.Visibility),
                cancellationToken);

            if (!outcome.IsSuccess)
                return MetadataSaveOutcome.Failed;

            if (!isTitle)
                DescriptionText = ToDescriptionText(value);

            return MetadataSaveOutcome.Saved;
        }

        public void RequestDeletePlaylist()
        {
            var playlist = _collection?.Playlist;

            if (!CanDeletePlaylist || playlist == null)
                return;

            _playlistPendingDelete = playlist.Id;
            DeleteConfirmationMessage = UiTextFormatter.Format(UiText.DeletePlaylistConfirmationFormat, playlist.Name);
            IsDeleteConfirmationOpen = true;
        }

        public bool TryDismiss()
        {
            var wasOpen = IsDeleteConfirmationOpen;
            IsDeleteConfirmationOpen = false;

            return wasOpen;
        }

        public Task ConfirmDeletePlaylistAsync(CancellationToken cancellationToken)
        {
            if (_playlistPendingDelete == null)
                return Task.CompletedTask;

            var playlistId = _playlistPendingDelete.Value;

            _playlistPendingDelete = null;

            return _edits.DeletePlaylistAsync(playlistId, cancellationToken);
        }

        static bool IsTitle(CollectionMetadataField field) => field switch
        {
            CollectionMetadataField.Title => true,
            CollectionMetadataField.Description => false,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };

        static string ToDescriptionText(string value) =>
            string.IsNullOrWhiteSpace(value) ? UiText.AddADescription : value;

        Task LeavePlaylistAsync(CancellationToken cancellationToken)
        {
            var playlist = SelectedCollection?.Playlist;

            return playlist != null ? _edits.LeavePlaylistAsync(playlist.Id, cancellationToken) : Task.CompletedTask;
        }

        Task AddTrackAsync(TrackViewModel? track, CancellationToken cancellationToken)
        {
            var playlist = SelectedCollection?.Playlist;

            return playlist != null && track != null
                ? _edits.AddTrackToPlaylistAsync(playlist.Id, track.Id, cancellationToken)
                : Task.CompletedTask;
        }

        Task RemoveTrackAsync(TrackViewModel? track, CancellationToken cancellationToken)
        {
            var playlist = SelectedCollection?.Playlist;

            return playlist != null && track != null
                ? _edits.RemoveTrackFromPlaylistAsync(playlist.Id, track.Id, cancellationToken)
                : Task.CompletedTask;
        }

        void OnBrowserPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(CollectionBrowser.Selected))
                NotifySelectionChanged();
        }

        void OnAccessPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => NotifyAccessChanged();

        void NotifySelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedCollection));
            NotifyAccessChanged();
            SetCollection(SelectedCollection);
        }

        void NotifyAccessChanged()
        {
            OnPropertyChanged(nameof(CanManagePlaylist));
            OnPropertyChanged(nameof(CanDeletePlaylist));
            OnPropertyChanged(nameof(CanLeavePlaylist));
            OnPropertyChanged(nameof(ShowDescription));
        }

        void NotifyTrackCommandsChanged()
        {
            AddTrackCommand.NotifyCanExecuteChanged();
            RemoveTrackCommand.NotifyCanExecuteChanged();
        }

        void SetCollection(CollectionViewModel? collection)
        {
            UnsubscribeTracksLoad();
            _collection = collection;
            if (_collection != null)
                _collection.TracksLoad.PropertyChanged += OnTracksLoadChanged;

            _searchDebouncer.Cancel();

            RefreshCollectionMetadata();
            RefreshTracks();

            OnPropertyChanged(nameof(Collection));
            OnPropertyChanged(nameof(SearchPlaceholder));
            NotifyPendingState();
        }

        void UnsubscribeTracksLoad()
        {
            if (_collection != null)
                _collection.TracksLoad.PropertyChanged -= OnTracksLoadChanged;
        }

        void OnTracksLoadChanged(object? sender, PropertyChangedEventArgs eventArgs) => NotifyPendingState();

        void NotifyPendingState()
        {
            OnPropertyChanged(nameof(IsPending));
            OnPropertyChanged(nameof(ShowContent));
            OnPropertyChanged(nameof(ShowControls));
            OnPropertyChanged(nameof(ShowEmptyState));
        }

        void OnCollectionTracksChanged(CollectionViewModel collection)
        {
            if (!ReferenceEquals(collection, _collection))
                return;

            RefreshCollectionMetadata();
            RefreshTracks();
        }

        void RefreshCollectionMetadata()
        {
            if (_collection == null)
            {
                TrackCountText = string.Empty;
                DurationText = string.Empty;
                DescriptionText = string.Empty;
                return;
            }

            var count = _collection.TrackCount ?? _collection.Tracks.Count;
            DescriptionText = string.IsNullOrWhiteSpace(_collection.Subtitle) && _collection.IsPlaylist
                ? UiText.AddADescription
                : _collection.Subtitle;
            TrackCountText = UiTextFormatter.Count(count, UiText.SongCountSingularFormat, UiText.SongCountFormat);

            var totalSeconds = _collection.Tracks.Sum(track => track.Track.Duration);
            DurationText = DurationFormatter.MinutesAndSeconds(totalSeconds);

            OnPropertyChanged(nameof(ShowDescription));
            OnPropertyChanged(nameof(ShowDescriptionAfterEdit));
        }

        void RefreshTracks()
        {
            DisplayedTracks.ShowMatches(_collection?.Tracks ?? Enumerable.Empty<TrackViewModel>(), SearchText);

            OnPropertyChanged(nameof(HasCollection));
            OnPropertyChanged(nameof(HasTracks));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }
}
