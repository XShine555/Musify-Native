using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Features.Library;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Collections
{
    /// <summary>
    /// The playlist and album detail page for one visit: the selected collection's track list and search, its count and
    /// duration text, inline title and description edits, and playlist deletion. Follows the library's selected collection
    /// while it is active.
    /// </summary>
    public sealed class CollectionDetailViewModel : ObservableObject
    {
        const string DescriptionPlaceholder = "Add a description";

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

        public bool HasCollection => _collection != null;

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
            var playlist = _collection?.Playlist;

            if (!CanEditMetadata || playlist == null)
                return null;

            MetadataValidationMessage = string.Empty;

            return field == CollectionMetadataField.Title ? playlist.Name : playlist.Description ?? string.Empty;
        }

        /// <summary>Validates and saves an inline edit. The editor's draft is passed in and kept by the caller on failure.</summary>
        public async Task<MetadataSaveOutcome> SaveMetadataAsync(CollectionMetadataField field, string value,
            CancellationToken cancellationToken)
        {
            var playlist = _collection?.Playlist;

            if (!CanEditMetadata || playlist == null)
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
            var playlist = _collection?.Playlist;

            if (!Library.CanManageSelectedCollection || playlist == null)
                return;

            _playlistPendingDelete = playlist.Id;
            DeleteConfirmationMessage = $"Delete playlist ‘{playlist.Name}’ permanently?";
            IsDeleteConfirmationOpen = true;
        }

        /// <summary>Deletes the playlist the user confirmed. The pending playlist is cleared before the request starts.</summary>
        public Task ConfirmDeletePlaylistAsync()
        {
            if (_playlistPendingDelete == null)
                return Task.CompletedTask;

            var playlistId = _playlistPendingDelete.Value;

            _playlistPendingDelete = null;

            return Library.DeletePlaylistAsync(playlistId, CancellationToken.None);
        }

        static string ToDescriptionText(string value) =>
            string.IsNullOrWhiteSpace(value) ? DescriptionPlaceholder : value;

        void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryViewModel.SelectedCollection))
                SetCollection(Library.SelectedCollection);
        }

        void SetCollection(CollectionViewModel? collection)
        {
            if (_collection != null)
                _collection.Tracks.CollectionChanged -= OnTracksChanged;
            _collection = collection;
            if (_collection != null)
                _collection.Tracks.CollectionChanged += OnTracksChanged;

            RefreshCollectionMetadata();
            RefreshTracks();

            OnPropertyChanged(nameof(Collection));
        }

        void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
        {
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
                ? DescriptionPlaceholder
                : _collection.Subtitle;
            TrackCountText = $"{count} {(count == 1 ? "song" : "songs")}";

            var totalSeconds = _collection.Tracks.Sum(track => track.Track.Duration);
            var duration = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
            DurationText = $"{(int)duration.TotalMinutes} min {duration.Seconds:00} s";

            OnPropertyChanged(nameof(ShowDescription));
            OnPropertyChanged(nameof(ShowDescriptionAfterEdit));
        }

        void RefreshTracks()
        {
            DisplayedTracks.Clear();

            if (_collection != null)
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
