using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Music
{
    public sealed class MusicLibraryViewModel : ObservableObject, IDisposable
    {
        readonly LibraryViewModel _library;

        string _searchText = string.Empty;

        string? _selectedGenre;

        MusicStatusFilter _selectedStatus = MusicStatusFilter.All;

        IReadOnlyList<string?> _genreOptions = [];

        bool _hasTracks;

        bool _hasNoMatchingTracks;

        string _headingText = string.Empty;

        string _subtitleText = string.Empty;

        string _deleteConfirmationMessage = string.Empty;

        bool _isDeleteConfirmationOpen;

        TrackViewModel? _pendingDeleteTrack;

        public MusicLibraryViewModel(LibraryViewModel library)
        {
            _library = library;
            _library.MyTracks.CollectionChanged += OnTracksChanged;
            RequestDeleteCommand = new RelayCommand<TrackViewModel?>(RequestDelete);
            ConfirmDeleteCommand = new AsyncRelayCommand(ConfirmDeleteAsync);

            Refresh();
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public IRelayCommand<TrackViewModel?> RequestDeleteCommand { get; }

        public IAsyncRelayCommand ConfirmDeleteCommand { get; }

        public IReadOnlyList<string?> GenreOptions
        {
            get => _genreOptions;
            private set => SetProperty(ref _genreOptions, value);
        }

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

        public bool IsDeleteConfirmationOpen
        {
            get => _isDeleteConfirmationOpen;
            set => SetProperty(ref _isDeleteConfirmationOpen, value);
        }

        public void Dispose() => _library.MyTracks.CollectionChanged -= OnTracksChanged;

        public void ResetFilters()
        {
            SearchText = string.Empty;
            SelectedGenre = null;
            SelectedStatus = MusicStatusFilter.All;
        }

        public void RequestDelete(TrackViewModel? track)
        {
            if (track == null || _library.IsLoading)
                return;

            _pendingDeleteTrack = track;
            DeleteConfirmationMessage = $"Delete ‘{track.Title}’ permanently?";
            IsDeleteConfirmationOpen = true;
        }

        public Task ConfirmDeleteAsync(CancellationToken cancellationToken)
        {
            var track = _pendingDeleteTrack;

            if (track == null)
                return Task.CompletedTask;

            _pendingDeleteTrack = null;

            return _library.DeleteTrackAsync(track.Id, token: cancellationToken);
        }

        void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        void Refresh()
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
                if (_selectedGenre != null && !genres.Contains(_selectedGenre))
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

        bool Matches(TrackViewModel track, string query) =>
            (query.Length == 0 || $"{track.Title} {track.ArtistName}".Contains(query, StringComparison.OrdinalIgnoreCase))
            && (_selectedGenre == null || track.Track.Tags.Contains(_selectedGenre))
            && MatchesStatus(track);

        bool MatchesStatus(TrackViewModel track)
        {
            var status = track.Track.AudioStatus;

            return _selectedStatus switch
            {
                MusicStatusFilter.All => true,
                MusicStatusFilter.Processed => status == TrackAudioStatus.Completed,
                MusicStatusFilter.Queued => status == TrackAudioStatus.Pending,
                MusicStatusFilter.Processing => status == TrackAudioStatus.Processing,
                MusicStatusFilter.Errors => status == TrackAudioStatus.Failed,
                _ => false
            };
        }
    }
}
