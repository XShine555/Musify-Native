using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Core.Features.Music
{
    /// <summary>
    /// The uploaded songs list: the search text, genre and status filters, the filtered list, its empty states and
    /// the pending delete confirmation. Derived from the library's tracks and recomputed when they or a filter change.
    /// </summary>
    public sealed class MusicLibraryViewModel : ObservableObject, IDisposable
    {
        private readonly LibraryViewModel _library;

        private string _searchText = string.Empty;

        private string? _selectedGenre;

        private MusicStatusFilter _selectedStatus = MusicStatusFilter.All;

        private IReadOnlyList<string?> _genreOptions = [];

        private bool _hasTracks;

        private bool _hasNoMatchingTracks;

        private string _headingText = string.Empty;

        private string _subtitleText = string.Empty;

        private string _deleteConfirmationMessage = string.Empty;

        private bool _isDeleteConfirmationOpen;

        private TrackViewModel? _pendingDeleteTrack;

        public MusicLibraryViewModel(LibraryViewModel library)
        {
            _library = library;
            _library.MyTracks.CollectionChanged += OnTracksChanged;

            Refresh();
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        /// <summary>The genre filter choices in display order. The first entry, null, means "All genres".</summary>
        public IReadOnlyList<string?> GenreOptions
        {
            get => _genreOptions;
            private set => SetProperty(ref _genreOptions, value);
        }

        /// <summary>The selected genre tag, or null for all genres.</summary>
        public string? SelectedGenre
        {
            get => _selectedGenre;
            set
            {
                if (SetProperty(ref _selectedGenre, value))
                    Refresh();
            }
        }

        public MusicStatusFilter SelectedStatus
        {
            get => _selectedStatus;
            set
            {
                if (SetProperty(ref _selectedStatus, value))
                    Refresh();
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    Refresh();
            }
        }

        public bool HasTracks
        {
            get => _hasTracks;
            private set => SetProperty(ref _hasTracks, value);
        }

        public bool HasNoMatchingTracks
        {
            get => _hasNoMatchingTracks;
            private set => SetProperty(ref _hasNoMatchingTracks, value);
        }

        public string HeadingText
        {
            get => _headingText;
            private set => SetProperty(ref _headingText, value);
        }

        public string SubtitleText
        {
            get => _subtitleText;
            private set => SetProperty(ref _subtitleText, value);
        }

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

        public void Dispose() => _library.MyTracks.CollectionChanged -= OnTracksChanged;

        /// <summary>Clears the search and both filters. The uploaded songs page starts from an empty filter each time it opens.</summary>
        public void ResetFilters()
        {
            SearchText = string.Empty;
            SelectedGenre = null;
            SelectedStatus = MusicStatusFilter.All;
        }

        /// <summary>Asks for confirmation before deleting a song. Ignored while the application is loading.</summary>
        public void RequestDelete(TrackViewModel? track)
        {
            if (track is null || _library.IsLoading)
                return;

            _pendingDeleteTrack = track;
            DeleteConfirmationMessage = $"Delete ‘{track.Title}’ permanently?";
            IsDeleteConfirmationOpen = true;
        }

        /// <summary>Deletes the song the user confirmed. The pending song is cleared before the request starts.</summary>
        public Task ConfirmDeleteAsync()
        {
            if (_pendingDeleteTrack is not { } track)
                return Task.CompletedTask;

            _pendingDeleteTrack = null;

            return _library.DeleteTrackAsync(track.Id, token: CancellationToken.None);
        }

        private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        private void Refresh()
        {
            var genres = _library.MyTracks
                .SelectMany(track => track.Track.Tags)
                .Distinct()
                .Order(StringComparer.Ordinal)
                .ToArray();
            string?[] options = [null, .. genres];

            if (!options.SequenceEqual(GenreOptions))
            {
                GenreOptions = options;
                if (_selectedGenre is not null && !genres.Contains(_selectedGenre))
                {
                    _selectedGenre = null;
                    OnPropertyChanged(nameof(SelectedGenre));
                }
            }

            var query = _searchText.Trim();
            DisplayedTracks.Clear();
            foreach (var track in _library.MyTracks.Where(track => Matches(track, query)))
                DisplayedTracks.Add(track);

            HasTracks = _library.MyTracks.Count > 0;
            HasNoMatchingTracks = HasTracks && DisplayedTracks.Count == 0;
            HeadingText = HasTracks ? "Uploaded songs" : "Music";
            SubtitleText = HasTracks
                ? "Tap a song to play it, or use the pencil to edit it."
                : "Manage your songs and their details.";
        }

        private bool Matches(TrackViewModel track, string query) =>
            (query.Length == 0 || $"{track.Title} {track.ArtistName}".Contains(query, StringComparison.OrdinalIgnoreCase))
            && (_selectedGenre is null || track.Track.Tags.Contains(_selectedGenre))
            && MatchesStatus(track);

        private bool MatchesStatus(TrackViewModel track)
        {
            var status = track.Track.AudioStatus;

            return _selectedStatus switch
            {
                MusicStatusFilter.All => true,
                MusicStatusFilter.Processed => string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase),
                MusicStatusFilter.Queued => string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(status, "Queued", StringComparison.OrdinalIgnoreCase),
                MusicStatusFilter.Processing => string.Equals(status, "Processing", StringComparison.OrdinalIgnoreCase),
                MusicStatusFilter.Errors => string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase),
                _ => false
            };
        }
    }
}
