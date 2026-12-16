using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Collections
{
    public sealed class CollectionDetailViewModel : ObservableObject
    {
        readonly SearchDebouncer _searchDebouncer;

        CollectionViewModel? _collection;

        Guid? _playlistPendingDelete;

        bool _isActive;

        string _searchText = string.Empty;

        string _trackCountText = string.Empty;

        string _durationText = string.Empty;

        string _descriptionText = string.Empty;

        string _metadataValidationMessage = string.Empty;

        string _deleteConfirmationMessage = string.Empty;

        bool _isDeleteConfirmationOpen;

        public CollectionDetailViewModel(LibraryViewModel library, ObservableCollection<TrackViewModel> exploreTracks)
        {
            Library = library;
            _searchDebouncer = library.CreateSearchDebouncer(RefreshTracks);
            ExploreTracks = exploreTracks;
            RequestDeletePlaylistCommand = new RelayCommand(RequestDeletePlaylist);
            ConfirmDeletePlaylistCommand = new AsyncRelayCommand(ConfirmDeletePlaylistAsync);
            LeavePlaylistCommand = new AsyncRelayCommand(token => Library.SelectedCollection?.Playlist is Playlist playlist
                ? Library.LeavePlaylistAsync(playlist.Id, token)
                : Task.CompletedTask);
        }

        public LibraryViewModel Library { get; }

        public ObservableCollection<TrackViewModel> ExploreTracks { get; }

        public IRelayCommand RequestDeletePlaylistCommand { get; }

        public IAsyncRelayCommand ConfirmDeletePlaylistCommand { get; }

        public IAsyncRelayCommand LeavePlaylistCommand { get; }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public CollectionViewModel? Collection => _collection;

        public bool HasCollection => _collection != null;

        public bool HasTracks => _collection?.Tracks.Count > 0;

        public bool IsPending => _collection != null && _collection.TracksLoad.IsPending;

        public bool ShowContent => !IsPending;

        public bool ShowControls => HasCollection && !IsPending;

        public bool ShowEmptyState => HasCollection && !HasTracks && !IsPending;

        // As in the WebApp, only someone who can edit the playlist sees the hint of an empty description.
        public bool ShowDescription =>
            !string.IsNullOrWhiteSpace(_collection?.Subtitle)
            || (_collection?.IsPlaylist == true && Library.CanManageSelectedCollection);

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

        public string TrackCountText
        {
            get => _trackCountText;
            private set => SetProperty(ref _trackCountText, value);
        }

        public string DurationText
        {
            get => _durationText;
            private set => SetProperty(ref _durationText, value);
        }

        public string DescriptionText
        {
            get => _descriptionText;
            private set => SetProperty(ref _descriptionText, value);
        }

        public bool CanEditMetadata =>
            Library.CanManageSelectedCollection
            && !Library.IsLoading
            && _collection?.Playlist != null;

        public string MetadataValidationMessage
        {
            get => _metadataValidationMessage;
            private set
            {
                if (SetProperty(ref _metadataValidationMessage, value))
                    OnPropertyChanged(nameof(HasMetadataValidation));
            }
        }

        public bool HasMetadataValidation => MetadataValidationMessage.Length > 0;

        public string DeleteConfirmationMessage
        {
            get => _deleteConfirmationMessage;
            private set => SetProperty(ref _deleteConfirmationMessage, value);
        }

        public bool IsDeleteConfirmationOpen
        {
            get => _isDeleteConfirmationOpen;
            set => SetProperty(ref _isDeleteConfirmationOpen, value);
        }

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            Library.PropertyChanged += OnLibraryPropertyChanged;
            Library.CollectionTracksChanged += OnCollectionTracksChanged;

            SetCollection(Library.SelectedCollection);
        }

        public void Deactivate()
        {
            if (!_isActive)
                return;

            _isActive = false;
            Library.PropertyChanged -= OnLibraryPropertyChanged;
            Library.CollectionTracksChanged -= OnCollectionTracksChanged;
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
            await Library.ChangePlaylistAsync(
                playlist.Id,
                new ChangePlaylistRequest(isTitle ? value : playlist.Name, description, playlist.Visibility),
                cancellationToken);

            if (Library.HasError)
                return MetadataSaveOutcome.Failed;

            if (!isTitle)
                DescriptionText = ToDescriptionText(value);

            return MetadataSaveOutcome.Saved;
        }

        public void RequestDeletePlaylist()
        {
            var playlist = _collection?.Playlist;

            if (!Library.CanDeleteSelectedPlaylist || playlist == null)
                return;

            _playlistPendingDelete = playlist.Id;
            DeleteConfirmationMessage = UiTextFormatter.Format(UiText.DeletePlaylistConfirmationFormat, playlist.Name);
            IsDeleteConfirmationOpen = true;
        }

        public Task ConfirmDeletePlaylistAsync(CancellationToken cancellationToken)
        {
            if (_playlistPendingDelete == null)
                return Task.CompletedTask;

            var playlistId = _playlistPendingDelete.Value;

            _playlistPendingDelete = null;

            return Library.DeletePlaylistAsync(playlistId, cancellationToken);
        }

        static bool IsTitle(CollectionMetadataField field) => field switch
        {
            CollectionMetadataField.Title => true,
            CollectionMetadataField.Description => false,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
        };

        static string ToDescriptionText(string value) =>
            string.IsNullOrWhiteSpace(value) ? UiText.AddADescription : value;

        void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryViewModel.SelectedCollection))
                SetCollection(Library.SelectedCollection);

            if (eventArgs.PropertyName == nameof(LibraryViewModel.CanManageSelectedCollection))
                OnPropertyChanged(nameof(ShowDescription));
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
            var query = SearchText.Trim();
            var tracks = _collection == null
                ? []
                : _collection.Tracks.Where(track =>
                    string.IsNullOrEmpty(query)
                    || ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

            DisplayedTracks.Reconcile(tracks);

            for (var index = 0; index < DisplayedTracks.Count; index++)
                DisplayedTracks[index].RowNumber = index + 1;

            OnPropertyChanged(nameof(HasCollection));
            OnPropertyChanged(nameof(HasTracks));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }
}
