using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Music
{
    public sealed partial class MusicLibraryViewModel : ObservableObject, IDisposable, IDismissibleOverlay
    {
        const string LoadOperation = "Load music";

        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(250);

        readonly LibraryEdits _edits;

        readonly GenreCatalog _genres;

        readonly ITrackViewModelFactory _trackRows;

        readonly ILoadingScope _loading;

        readonly ITracksApi _tracks;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly LatestRequest _request;

        readonly HashSet<Guid> _displayedIds = [];

        bool _isActive;

        int _nextPage = 1;

        bool _hasMore;

        bool _isQueryChanged;

        string _searchText = string.Empty;

        string? _selectedGenre;

        MusicStatusFilter _selectedStatus = MusicStatusFilter.All;

        TrackViewModel? _pendingDeleteTrack;

        public MusicLibraryViewModel(
            LibraryEdits edits,
            GenreCatalog genres,
            ITrackViewModelFactory trackRows,
            TrackEditorViewModel trackEditor,
            EditorNavigation editors,
            ILoadingScope loading,
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            IErrorReporter errors,
            PlayBackSources sources,
            TimeProvider time)
        {
            _edits = edits;
            _genres = genres;
            _trackRows = trackRows;
            _loading = loading;
            EditTrackCommand = trackEditor.EditCommand;
            UploadCommand = editors.UploadCommand;
            _tracks = api.Tracks;
            _session = session;
            _background = background;
            _errors = errors;
            _request = new LatestRequest(session, time);
            _genres.Genres.CollectionChanged += OnGenresChanged;
            _edits.TrackChanged += OnTrackChanged;
            sources.Register(PlayBackSourceKind.List, DisplayedTracks);
            GenreFilter.SelectionChanged += (_, _) => SelectedGenre = GenreFilter.Selected;
            RequestDeleteCommand = new RelayCommand<TrackViewModel?>(RequestDelete);
            ConfirmDeleteCommand = new AsyncRelayCommand(ConfirmDeleteAsync);
            RetryCommand = new AsyncRelayCommand(RetryAsync);
            UpdateHeading(hasTracks: false);
        }

        public BatchedObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public GenreFilterViewModel GenreFilter { get; } = new GenreFilterViewModel();

        public IRelayCommand UploadCommand { get; }

        public IRelayCommand<TrackViewModel> EditTrackCommand { get; }

        public IRelayCommand<TrackViewModel?> RequestDeleteCommand { get; }

        public IAsyncRelayCommand ConfirmDeleteCommand { get; }

        public IAsyncRelayCommand RetryCommand { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
        public partial bool HasLoadError { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowsLibrary))]
        public partial bool IsPending { get; private set; }

        [ObservableProperty]
        public partial bool IsLoadingMore { get; private set; }

        public bool ShowsLibrary => HasTracks || IsPending;

        public bool ShowEmptyState => !HasTracks && !IsLoading && !HasLoadError;

        public string? SelectedGenre
        {
            get => _selectedGenre;
            set
            {
                if (!SetProperty(ref _selectedGenre, value))
                    return;

                GenreFilter.Selected = value;
                _isQueryChanged = true;
                ScheduleReload(TimeSpan.Zero);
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
                ScheduleReload(TimeSpan.Zero);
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
                ScheduleReload(_searchDelay);
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowEmptyState), nameof(ShowsLibrary))]
        public partial bool HasTracks { get; private set; }

        [ObservableProperty]
        public partial bool HasNoMatchingTracks { get; private set; }

        [ObservableProperty]
        public partial string HeadingText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string SubtitleText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string DescriptionText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string DeleteConfirmationMessage { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial bool IsDeleteConfirmationOpen { get; set; }

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            ResetFilters();
            _isQueryChanged = true;
            ScheduleReload(TimeSpan.Zero);
            _background.Run(_genres.LoadAsync, "Load music filters");
        }

        public void Deactivate()
        {
            _isActive = false;
            CancelRequest();
        }

        public void Dispose()
        {
            Deactivate();
            _genres.Genres.CollectionChanged -= OnGenresChanged;
            _edits.TrackChanged -= OnTrackChanged;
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
            if (track == null || _loading.IsLoading)
                return;

            _pendingDeleteTrack = track;
            DeleteConfirmationMessage = UiTextFormatter.Format(UiText.DeleteSongConfirmationFormat, track.Title);
            IsDeleteConfirmationOpen = true;
        }

        public bool TryDismiss()
        {
            var wasOpen = IsDeleteConfirmationOpen;
            IsDeleteConfirmationOpen = false;

            return wasOpen;
        }

        public async Task ConfirmDeleteAsync(CancellationToken cancellationToken)
        {
            var track = _pendingDeleteTrack;

            if (track == null)
                return;

            _pendingDeleteTrack = null;

            await _edits.DeleteMusicTrackAsync(track, cancellationToken);
            await ReloadAsync(cancellationToken);
        }

        public Task ReloadAsync(CancellationToken cancellationToken) =>
            ReloadAsync(TimeSpan.Zero, cancellationToken);

        public Task LoadNextPageAsync(CancellationToken cancellationToken) =>
            IsLoading || HasLoadError || !_hasMore
                ? Task.CompletedTask
                : LoadPageAsync(TimeSpan.Zero, cancellationToken);

        public void RequestNextPage()
        {
            if (_isActive && !IsLoading && !HasLoadError && _hasMore)
                _background.Run(LoadNextPageAsync, "Load more music");
        }

        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadPageAsync(TimeSpan.Zero, cancellationToken);

        void ScheduleReload(TimeSpan delay)
        {
            if (_isActive)
                _background.Run(token => ReloadAsync(delay, token), LoadOperation);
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

            ScheduleReload(TimeSpan.Zero);
        }

        void OnGenresChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateGenreOptions();

        void OnTrackChanged(Track track)
        {
            var filters = GetFilters();
            if (filters.IsActive)
            {
                ScheduleReload(TimeSpan.Zero);
                return;
            }

            for (var index = 0; index < DisplayedTracks.Count; index++)
            {
                if (DisplayedTracks[index].Id != track.Id)
                    continue;

                var previous = DisplayedTracks[index];
                var replacement = _trackRows.CreateTrack(track);
                replacement.RowNumber = previous.RowNumber;
                replacement.ListTrackCount = previous.ListTrackCount;
                DisplayedTracks[index] = replacement;
                UpdateGenreOptions();
                return;
            }
        }

        void UpdateGenreOptions()
        {
            var genres = _genres.Genres.Select(genre => genre.Genre)
                .Concat(DisplayedTracks.SelectMany(track => track.Track.Tags))
                .Concat(SelectedGenre == null ? [] : [SelectedGenre])
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal);

            GenreFilter.SetGenres(genres);
        }

        Task ReloadAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            CancelRequest();
            _nextPage = 1;
            _hasMore = false;

            return LoadPageAsync(delay, cancellationToken);
        }

        void CancelRequest()
        {
            _request.Cancel();
            ShowIdle();
        }

        void ShowIdle()
        {
            IsLoading = false;
            IsPending = false;
            IsLoadingMore = false;
        }

        async Task LoadPageAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            if (_session.CurrentUser == null)
            {
                CancelRequest();
                HasLoadError = false;
                ShowFirstPage(hasTracks: false, []);
                return;
            }

            IsLoading = true;
            HasLoadError = false;

            var result = await _request.RunAsync(ShowNextPageAsync, delay, cancellationToken);
            if (!result.IsLatest)
                return;

            ShowIdle();
            if (result.Error == null)
                return;

            HasLoadError = true;
            _errors.Report(result.Error);
        }

        async Task ShowNextPageAsync(SessionLease lease, CancellationToken cancellationToken)
        {
            var userId = lease.UserId ?? throw new SignInRequiredException();
            var pageNumber = _nextPage;
            var filters = GetFilters();
            IsPending = pageNumber == 1 && (_isQueryChanged || DisplayedTracks.Count == 0);
            IsLoadingMore = pageNumber > 1;

            var page = await _tracks.GetUserTracksAsync(
                userId,
                pageNumber,
                MusifyApiHttp.DefaultPageSize,
                filters,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (page.PageNumber != pageNumber || (page.HasNextPage && page.Items.Count == 0))
                throw new InvalidDataException("The Web API returned an invalid music page.");

            var ownedTracks = page.Items.Where(track => track.OwnerUserId == userId);
            if (pageNumber == 1)
                ShowFirstPage(page.TotalItemCount > 0 || filters.IsActive, CreateRows(ownedTracks, page.TotalItemCount));
            else
                DisplayedTracks.AppendRange(CreateRows(ownedTracks, page.TotalItemCount));

            _nextPage++;
            _isQueryChanged = false;
            _hasMore = page.HasNextPage;
            HasNoMatchingTracks = HasTracks && DisplayedTracks.Count == 0;
            UpdateGenreOptions();
        }

        void ShowFirstPage(bool hasTracks, IEnumerable<TrackViewModel> rows)
        {
            _displayedIds.Clear();
            DisplayedTracks.ReplaceAll(rows);
            UpdateHeading(hasTracks);
        }

        IEnumerable<TrackViewModel> CreateRows(IEnumerable<Track> tracks, int trackCount)
        {
            foreach (var track in tracks)
            {
                if (!_displayedIds.Add(track.Id))
                    continue;

                var row = _trackRows.CreateTrack(track);
                row.RowNumber = _displayedIds.Count;
                row.ListTrackCount = trackCount;
                yield return row;
            }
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
