using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Music
{
    public sealed class MusicLibraryViewModel : ObservableObject, IDisposable, IPartialTrackList
    {
        readonly LibraryViewModel _library;

        readonly ITracksApi _tracks;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly TimeProvider _time;

        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(250);

        CancellationTokenSource? _request;

        bool _isActive;

        int _nextPage = 1;

        bool _hasMore;

        bool _isLoading;

        bool _hasLoadError;

        bool _isPending;

        bool _isLoadingMore;

        // Rows of another query are not worth keeping on screen while the next one loads.
        bool _isQueryChanged;

        readonly HashSet<Guid> _displayedIds = [];

        string _searchText = string.Empty;

        string? _selectedGenre;

        MusicStatusFilter _selectedStatus = MusicStatusFilter.All;

        IReadOnlyList<string?> _genreOptions = [];

        bool _hasTracks;

        bool _hasNoMatchingTracks;

        string _headingText = string.Empty;

        string _subtitleText = string.Empty;

        string _descriptionText = string.Empty;

        string _deleteConfirmationMessage = string.Empty;

        bool _isDeleteConfirmationOpen;

        TrackViewModel? _pendingDeleteTrack;

        public MusicLibraryViewModel(
            LibraryViewModel library,
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            IErrorReporter errors,
            PlayBackSources sources,
            TimeProvider time)
        {
            _library = library;
            _tracks = api.Tracks;
            _session = session;
            _background = background;
            _errors = errors;
            _time = time;
            _library.AvailableGenres.CollectionChanged += OnGenresChanged;
            _library.TrackChanged += OnTrackChanged;
            _library.RegisterPartialList(this);
            sources.Register(DisplayedTracks);
            GenreFilter.SelectionChanged += (_, _) => SelectedGenre = GenreFilter.Selected;
            RequestDeleteCommand = new RelayCommand<TrackViewModel?>(RequestDelete);
            ConfirmDeleteCommand = new AsyncRelayCommand(ConfirmDeleteAsync);
            RetryCommand = new AsyncRelayCommand(RetryAsync);
            UpdateHeading(hasTracks: false);
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public bool Contains(TrackViewModel track) => DisplayedTracks.Contains(track);

        // The searchable genre menu; SelectedGenre stays the filter the list reads.
        public GenreFilterViewModel GenreFilter { get; } = new GenreFilterViewModel();

        public IRelayCommand<TrackViewModel?> RequestDeleteCommand { get; }

        public IAsyncRelayCommand ConfirmDeleteCommand { get; }

        public IAsyncRelayCommand RetryCommand { get; }

        public bool IsLoading
        {
            get => _isLoading;
            private set
            {
                if (SetProperty(ref _isLoading, value))
                    OnPropertyChanged(nameof(ShowEmptyState));
            }
        }

        public bool HasLoadError
        {
            get => _hasLoadError;
            private set
            {
                if (SetProperty(ref _hasLoadError, value))
                    OnPropertyChanged(nameof(ShowEmptyState));
            }
        }

        // The first page of a new list or query is being read.
        public bool IsPending
        {
            get => _isPending;
            private set
            {
                if (SetProperty(ref _isPending, value))
                    OnPropertyChanged(nameof(ShowsLibrary));
            }
        }

        public bool IsLoadingMore
        {
            get => _isLoadingMore;
            private set => SetProperty(ref _isLoadingMore, value);
        }

        // The card with the filters stays while its rows load.
        public bool ShowsLibrary => HasTracks || IsPending;

        public bool ShowEmptyState => !HasTracks && !IsLoading && !HasLoadError;

        public bool IsPartial =>
            _hasMore || !string.IsNullOrWhiteSpace(SearchText) || SelectedGenre != null
            || SelectedStatus != MusicStatusFilter.All;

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
                if (!SetProperty(ref _selectedGenre, value))
                    return;

                GenreFilter.Selected = value;
                _isQueryChanged = true;
                ScheduleReload(debounce: false);
            }
        }

        public MusicStatusFilter SelectedStatus
        {
            get => _selectedStatus;
            set
            {
                ArgumentOutOfRangeException.ThrowIfEqual(value, MusicStatusFilter.Unknown);

                if (!SetProperty(ref _selectedStatus, value))
                    return;

                _isQueryChanged = true;
                ScheduleReload(debounce: false);
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (!SetProperty(ref _searchText, value ?? string.Empty))
                    return;

                _isQueryChanged = true;
                ScheduleReload(debounce: true);
            }
        }

        public bool HasTracks
        {
            get => _hasTracks;
            private set
            {
                if (!SetProperty(ref _hasTracks, value))
                    return;

                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(ShowsLibrary));
            }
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

        // The compact header description.
        public string SubtitleText
        {
            get => _subtitleText;
            private set => SetProperty(ref _subtitleText, value);
        }

        // The desktop header description, longer than SubtitleText while the library is empty.
        public string DescriptionText
        {
            get => _descriptionText;
            private set => SetProperty(ref _descriptionText, value);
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

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            ResetFilters();
            _isQueryChanged = true;
            ScheduleReload(debounce: false);
            _background.Run(_library.LoadAvailableGenresAsync, "Load music filters");
        }

        public void Deactivate()
        {
            _isActive = false;
            CancelRequest();
        }

        public void Dispose()
        {
            Deactivate();
            _library.AvailableGenres.CollectionChanged -= OnGenresChanged;
            _library.TrackChanged -= OnTrackChanged;
        }

        public void ResetFilters()
        {
            SetProperty(ref _searchText, string.Empty, nameof(SearchText));
            SetProperty(ref _selectedGenre, null, nameof(SelectedGenre));
            GenreFilter.Reset();
            SetProperty(ref _selectedStatus, MusicStatusFilter.All, nameof(SelectedStatus));
        }

        public void RequestDelete(TrackViewModel? track)
        {
            if (track == null || _library.IsLoading)
                return;

            _pendingDeleteTrack = track;
            DeleteConfirmationMessage = UiTextFormatter.Format(UiText.DeleteSongConfirmationFormat, track.Title);
            IsDeleteConfirmationOpen = true;
        }

        public async Task ConfirmDeleteAsync(CancellationToken cancellationToken)
        {
            var track = _pendingDeleteTrack;

            if (track == null)
                return;

            _pendingDeleteTrack = null;

            await _library.DeleteMusicTrackAsync(track, cancellationToken);
            await ReloadAsync(cancellationToken);
        }

        public Task ReloadAsync(CancellationToken cancellationToken) =>
            ReloadAsync(debounce: false, cancellationToken);

        public Task LoadNextPageAsync(CancellationToken cancellationToken) =>
            IsLoading || HasLoadError || !_hasMore
                ? Task.CompletedTask
                : LoadPageAsync(debounce: false, cancellationToken);

        public void RequestNextPage()
        {
            if (_isActive && !IsLoading && !HasLoadError && _hasMore)
                _background.Run(LoadNextPageAsync, "Load more music");
        }

        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadPageAsync(debounce: false, cancellationToken);

        void ScheduleReload(bool debounce)
        {
            if (_isActive)
                _background.Run(token => ReloadAsync(debounce, token), "Load music");
        }

        internal void OnSessionChanged(SessionChange change)
        {
            if (change.IdentityChanged)
            {
                CancelRequest();
                ResetFilters();
                _nextPage = 1;
                _hasMore = false;
                HasLoadError = false;
                _pendingDeleteTrack = null;
                IsDeleteConfirmationOpen = false;
                DisplayedTracks.Clear();
                _displayedIds.Clear();
                UpdateHeading(hasTracks: false);
            }

            ScheduleReload(debounce: false);
        }

        void OnGenresChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateGenreOptions();

        void OnTrackChanged(Track track)
        {
            var filters = GetFilters();
            if (filters.Search != null || filters.Genre != null || filters.AudioStatus.HasValue)
            {
                ScheduleReload(debounce: false);
                return;
            }

            for (var index = 0; index < DisplayedTracks.Count; index++)
            {
                if (DisplayedTracks[index].Id != track.Id)
                    continue;

                var previous = DisplayedTracks[index];
                var replacement = _library.CreateTrack(track);
                replacement.RowNumber = previous.RowNumber;
                replacement.ListTrackCount = previous.ListTrackCount;
                DisplayedTracks[index] = replacement;
                UpdateGenreOptions();
                return;
            }
        }

        void UpdateGenreOptions()
        {
            var genres = _library.AvailableGenres.Select(genre => genre.Genre)
                .Concat(DisplayedTracks.SelectMany(track => track.Track.Tags))
                .Concat(SelectedGenre == null ? [] : [SelectedGenre])
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal);
            string?[] options = [null, .. genres];
            if (!options.SequenceEqual(GenreOptions))
                GenreOptions = options;

            GenreFilter.SetGenres(options.OfType<string>());
        }

        Task ReloadAsync(bool debounce, CancellationToken cancellationToken)
        {
            CancelRequest();
            _nextPage = 1;
            _hasMore = false;
            return LoadPageAsync(debounce, cancellationToken);
        }

        void CancelRequest()
        {
            var request = _request;
            _request = null;
            request?.Cancel();
            IsLoading = false;
            IsPending = false;
            IsLoadingMore = false;
        }

        async Task LoadPageAsync(bool debounce, CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            var userId = lease.UserId;
            var pageNumber = _nextPage;
            var filters = GetFilters();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _request = request;
            IsLoading = true;
            HasLoadError = false;

            try
            {
                if (userId == null)
                {
                    ApplyFirstPage(hasTracks: false);
                    return;
                }

                if (debounce)
                    await Task.Delay(_searchDelay, _time, request.Token);

                IsPending = pageNumber == 1 && (_isQueryChanged || DisplayedTracks.Count == 0);
                IsLoadingMore = pageNumber > 1;
                var page = await _tracks.GetUserTracksAsync(
                    userId, pageNumber, MusifyApiHttp.DefaultPageSize, filters, request.Token);
                request.Token.ThrowIfCancellationRequested();
                lease.ThrowIfStale();
                if (page.PageNumber != pageNumber || (page.HasNextPage && page.Items.Count == 0))
                    throw new InvalidDataException("The Web API returned an invalid music page.");

                if (pageNumber == 1)
                    ApplyFirstPage(page.TotalItemCount > 0 || filters.Search != null
                        || filters.Genre != null || filters.AudioStatus.HasValue);

                foreach (var track in page.Items)
                {
                    if (track.OwnerUserId == userId && _displayedIds.Add(track.Id))
                    {
                        var row = _library.CreateTrack(track);
                        row.RowNumber = DisplayedTracks.Count + 1;
                        row.ListTrackCount = page.TotalItemCount;
                        DisplayedTracks.Add(row);
                    }
                }

                _nextPage++;
                _isQueryChanged = false;
                _hasMore = page.HasNextPage;
                HasNoMatchingTracks = HasTracks && DisplayedTracks.Count == 0;
                UpdateGenreOptions();
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                return;
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested && lease.IsCurrent)
                {
                    HasLoadError = true;
                    _errors.Report(exception);
                }
            }
            finally
            {
                if (ReferenceEquals(_request, request))
                {
                    _request = null;
                    IsLoading = false;
                    IsPending = false;
                    IsLoadingMore = false;
                }
            }
        }

        void ApplyFirstPage(bool hasTracks)
        {
            DisplayedTracks.Clear();
            _displayedIds.Clear();
            UpdateHeading(hasTracks);
        }

        void UpdateHeading(bool hasTracks)
        {
            HasTracks = hasTracks;
            HasNoMatchingTracks = false;
            HeadingText = HasTracks ? UiText.UploadedSongs : UiText.Music;
            SubtitleText = HasTracks ? UiText.MusicPageSubtitle : UiText.MusicEmptyCompactDescription;
            DescriptionText = HasTracks ? UiText.MusicPageSubtitle : UiText.MusicEmptyDescription;
        }

        UserTrackFilters GetFilters()
        {
            TrackAudioStatus? status = _selectedStatus switch
            {
                MusicStatusFilter.All => null,
                MusicStatusFilter.Processed => TrackAudioStatus.Completed,
                MusicStatusFilter.Queued => TrackAudioStatus.Pending,
                MusicStatusFilter.Processing => TrackAudioStatus.Processing,
                MusicStatusFilter.Errors => TrackAudioStatus.Failed,
                _ => throw new InvalidOperationException("The music status filter is not set.")
            };

            var search = SearchText.Trim();
            return new UserTrackFilters(search.Length == 0 ? null : search, SelectedGenre, status);
        }
    }
}
