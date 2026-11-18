using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Features.Library;
using Native.Core.Models.Playlists;
using Native.Core.ViewModels;

namespace Native.Core.Features.Collections
{
    /// <summary>
    /// The playlist and album detail page for one visit: the selected collection's track list and search, its count and
    /// duration text, inline title and description edits, and playlist deletion. Follows the library's selected collection
    /// while it is active.
    /// </summary>
    public sealed class CollectionDetailViewModel : ObservableObject
    {
        private const string DescriptionPlaceholder = "Add a description";

        private CollectionViewModel? _collection;

        private Guid? _playlistPendingDelete;

        private bool _isActive;

        private string _searchText = string.Empty;

        private string _trackCountText = string.Empty;

        private string _durationText = string.Empty;

        private string _descriptionText = string.Empty;

        private string _metadataValidationMessage = string.Empty;

        private string _deleteConfirmationMessage = string.Empty;

        private bool _isDeleteConfirmationOpen;

        public CollectionDetailViewModel(LibraryViewModel library, ObservableCollection<TrackViewModel> exploreTracks,
            ICommand exploreCommand)
        {
            Library = library;
            ExploreTracks = exploreTracks;
            ExploreCommand = exploreCommand;
        }

        public LibraryViewModel Library { get; }

        public ObservableCollection<TrackViewModel> ExploreTracks { get; }

        public ICommand ExploreCommand { get; }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public CollectionViewModel? Collection => _collection;

        public bool HasCollection => _collection is not null;

        public bool HasTracks => _collection?.Tracks.Count > 0;

        public bool ShowEmptyState => HasCollection && !HasTracks;

        /// <summary>Whether the description line applies: playlists always show one, so they can be given a description.</summary>
        public bool ShowDescription =>
            _collection?.IsPlaylist == true
            || !string.IsNullOrWhiteSpace(_collection?.Subtitle);

        /// <summary>Whether the description line returns after an edit closes, even when it is empty.</summary>
        public bool ShowDescriptionAfterEdit =>
            !string.IsNullOrWhiteSpace(_collection?.Playlist?.Description)
            || CanEditMetadata;

        /// <summary>The track filter, matched against title and artist. Blank shows every track.</summary>
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    RefreshTracks();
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

        /// <summary>True when the signed-in owner can edit the playlist metadata and no request is running.</summary>
        public bool CanEditMetadata =>
            Library.CanManageSelectedCollection
            && !Library.IsLoading
            && _collection?.Playlist is not null;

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

        /// <summary>Whether the delete confirmation is shown. The confirmation panel also writes false when it closes.</summary>
        public bool IsDeleteConfirmationOpen
        {
            get => _isDeleteConfirmationOpen;
            set => SetProperty(ref _isDeleteConfirmationOpen, value);
        }

        /// <summary>Starts following the library's selected collection. Calling it again while active does nothing.</summary>
        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            Library.PropertyChanged += OnLibraryPropertyChanged;

            SetCollection(Library.SelectedCollection);
        }

        public void Deactivate()
        {
            if (!_isActive)
                return;

            _isActive = false;
            Library.PropertyChanged -= OnLibraryPropertyChanged;

            SetCollection(null);
        }

        /// <summary>Returns the value an inline editor starts with, or null when the owner cannot edit the playlist.</summary>
        public string? BeginMetadataEdit(CollectionMetadataField field)
        {
            if (!CanEditMetadata || _collection?.Playlist is not { } playlist)
                return null;

            MetadataValidationMessage = string.Empty;

            return field == CollectionMetadataField.Title ? playlist.Name : playlist.Description ?? string.Empty;
        }

        /// <summary>Validates and saves an inline edit. The editor's draft is passed in and kept by the caller on failure.</summary>
        public async Task<MetadataSaveOutcome> SaveMetadataAsync(CollectionMetadataField field, string value,
            CancellationToken cancellationToken)
        {
            if (!CanEditMetadata || _collection?.Playlist is not { } playlist)
                return MetadataSaveOutcome.NotEditable;

            var isTitle = field == CollectionMetadataField.Title;
            var original = isTitle ? playlist.Name : playlist.Description ?? string.Empty;
            if (string.Equals(value, original, StringComparison.Ordinal))
            {
                if (!isTitle)
                    DescriptionText = ToDescriptionText(value);
                return MetadataSaveOutcome.Unchanged;
            }

            var validation = isTitle && (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 50)
                ? "Enter a playlist name of up to 50 characters."
                : !isTitle && value.Length > 256 ? "Keep the description within 256 characters."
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

        /// <summary>Asks for confirmation before deleting the selected playlist. Ignored when the owner cannot manage it.</summary>
        public void RequestDeletePlaylist()
        {
            if (!Library.CanManageSelectedCollection || _collection?.Playlist is not { } playlist)
                return;

            _playlistPendingDelete = playlist.Id;
            DeleteConfirmationMessage = $"Delete playlist ‘{playlist.Name}’ permanently?";
            IsDeleteConfirmationOpen = true;
        }

        /// <summary>Deletes the playlist the user confirmed. The pending playlist is cleared before the request starts.</summary>
        public Task ConfirmDeletePlaylistAsync()
        {
            if (_playlistPendingDelete is not { } playlistId)
                return Task.CompletedTask;

            _playlistPendingDelete = null;

            return Library.DeletePlaylistAsync(playlistId, CancellationToken.None);
        }

        private static string ToDescriptionText(string value) =>
            string.IsNullOrWhiteSpace(value) ? DescriptionPlaceholder : value;

        private void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryViewModel.SelectedCollection))
                SetCollection(Library.SelectedCollection);
        }

        private void SetCollection(CollectionViewModel? collection)
        {
            if (_collection is not null)
                _collection.Tracks.CollectionChanged -= OnTracksChanged;
            _collection = collection;
            if (_collection is not null)
                _collection.Tracks.CollectionChanged += OnTracksChanged;

            RefreshCollectionMetadata();
            RefreshTracks();

            OnPropertyChanged(nameof(Collection));
        }

        private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
        {
            RefreshCollectionMetadata();
            RefreshTracks();
        }

        private void RefreshCollectionMetadata()
        {
            if (_collection is null)
            {
                TrackCountText = string.Empty;
                DurationText = string.Empty;
                DescriptionText = string.Empty;
                return;
            }

            var count = _collection.TrackCount ?? _collection.Tracks.Count;
            DescriptionText = string.IsNullOrWhiteSpace(_collection.Subtitle) && _collection.IsPlaylist
                ? DescriptionPlaceholder
                : _collection.Subtitle;
            TrackCountText = $"{count} {(count == 1 ? "song" : "songs")}";

            var totalSeconds = _collection.Tracks.Sum(track => track.Track.Duration);
            var duration = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
            DurationText = $"{(int)duration.TotalMinutes} min {duration.Seconds:00} s";

            OnPropertyChanged(nameof(ShowDescription));
            OnPropertyChanged(nameof(ShowDescriptionAfterEdit));
        }

        private void RefreshTracks()
        {
            DisplayedTracks.Clear();

            if (_collection is not null)
            {
                var query = SearchText.Trim();
                foreach (var track in _collection.Tracks.Where(track =>
                             string.IsNullOrEmpty(query)
                             || ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase)))
                {
                    track.RowNumber = DisplayedTracks.Count + 1;
                    DisplayedTracks.Add(track);
                }
            }

            OnPropertyChanged(nameof(HasCollection));
            OnPropertyChanged(nameof(HasTracks));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }
}
