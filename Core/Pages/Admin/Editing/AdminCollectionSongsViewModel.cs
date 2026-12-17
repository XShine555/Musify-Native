using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Songs;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    // The songs of one playlist or album in its administration editor. They load only when the editor opens, and the
    // edits stay local because saving is not available yet, as in the WebApp.
    public sealed partial class AdminCollectionSongsViewModel : ObservableObject
    {
        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

        static readonly CompositeFormat _songsCount = CompositeFormat.Parse(UiText.AdminCollectionSongsCountFormat);

        static readonly CompositeFormat _couldNotLoad = CompositeFormat.Parse(UiText.AdminCollectionSongsCouldNotLoadFormat);

        static readonly CompositeFormat _noSongs = CompositeFormat.Parse(UiText.AdminCollectionHasNoSongsFormat);

        static readonly CompositeFormat _remove = CompositeFormat.Parse(UiText.RemoveFromCollectionFormat);

        static readonly CompositeFormat _searchSongs = CompositeFormat.Parse(UiText.SearchSongsInCollectionFormat);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly TimeProvider _time;

        readonly AdminCollectionKind _kind;

        readonly Guid _collectionId;

        CancellationTokenSource? _songsRequest;

        CancellationTokenSource? _candidatesRequest;

        IReadOnlyList<AdminCollectionSong> _candidates = [];

        AdminLoadState _candidatesState = AdminLoadState.Loading;

        string _candidateSearch = string.Empty;

        string _songFilter = string.Empty;

        public AdminCollectionSongsViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            AdminCollectionKind kind,
            Guid collectionId)
        {
            _api = api;
            _session = session;
            _background = background;
            _time = time;
            _kind = kind;
            _collectionId = collectionId;
            Songs.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(LabelText));
                OnPropertyChanged(nameof(IsEmpty));
                AddOptions = BuildAddOptions();
                NotifyVisibleSongs();
            };
            AddOptions = BuildAddOptions();
        }

        public ObservableCollection<AdminCollectionSong> Songs { get; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(LabelText), nameof(IsEmpty), nameof(IsLoading), nameof(HasLoadError), nameof(HasSongs))]
        public partial AdminLoadState SongsState { get; private set; } = AdminLoadState.Loading;

        [ObservableProperty]
        public partial IReadOnlyList<AdminCollectionSongOption> AddOptions { get; private set; }

        public string LabelText => SongsState == AdminLoadState.Ready
            ? string.Format(CultureInfo.InvariantCulture, _songsCount, Songs.Count)
            : UiText.Songs;

        public bool IsLoading => SongsState == AdminLoadState.Loading;

        public bool HasLoadError => SongsState == AdminLoadState.Failed;

        public bool IsEmpty => SongsState == AdminLoadState.Ready && Songs.Count == 0;

        public bool HasSongs => SongsState == AdminLoadState.Ready && Songs.Count > 0;

        // The songs in their order, or null while they load or after they failed, so a change never drops them.
        public IReadOnlyList<Guid>? TrackIds => SongsState == AdminLoadState.Ready
            ? Songs.Select(song => song.Id).ToArray()
            : null;

        public string SongFilter
        {
            get => _songFilter;
            set
            {
                if (SetProperty(ref _songFilter, value ?? string.Empty))
                    NotifyVisibleSongs();
            }
        }

        public IReadOnlyList<AdminCollectionSong> VisibleSongs => Songs
            .Where(song => song.Title.Contains(SongFilter.Trim(), StringComparison.CurrentCultureIgnoreCase))
            .ToArray();

        public bool HasNoFilterMatches => HasSongs && VisibleSongs.Count == 0;

        public string SongSearchLabel => string.Format(CultureInfo.InvariantCulture, _searchSongs, KindName);

        public string LoadErrorText => string.Format(CultureInfo.InvariantCulture, _couldNotLoad, KindName);

        public string EmptyText => string.Format(CultureInfo.InvariantCulture, _noSongs, KindName);

        public string CandidateSearch
        {
            get => _candidateSearch;
            set
            {
                if (SetProperty(ref _candidateSearch, value ?? string.Empty))
                    _background.Run(token => SearchCandidatesAsync(debounce: true, token), "Search administration songs to add");
            }
        }

        // A chosen song is added right away, and the dropdown returns to its prompt.
        public AdminCollectionSongOption? SelectedAddOption
        {
            get => null;
            set
            {
                if (value?.Song != null && !Songs.Any(song => song.Id == value.Song.Id))
                {
                    // The new song goes last, so a filter must not hide it.
                    SongFilter = string.Empty;
                    Songs.Add(value.Song);
                }

                OnPropertyChanged();
            }
        }

        string KindName => _kind == AdminCollectionKind.Album ? UiText.AlbumLowercase : UiText.PlaylistLowercase;

        public void Open()
        {
            _background.Run(LoadSongsAsync, "Load administration collection songs");
            _background.Run(token => SearchCandidatesAsync(debounce: false, token), "Search administration songs to add");
        }

        public void Close()
        {
            _songsRequest?.Cancel();
            _candidatesRequest?.Cancel();
        }

        [RelayCommand]
        void Remove(AdminCollectionSong? song)
        {
            if (song != null)
                Songs.Remove(song);
        }

        async Task LoadSongsAsync(CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _songsRequest = request;
            SongsState = AdminLoadState.Loading;

            try
            {
                var tracks = _kind == AdminCollectionKind.Album
                    ? await _api.Admin.GetAlbumTracksAsync(_collectionId, request.Token)
                    : await _api.Admin.GetPlaylistTracksAsync(_collectionId, request.Token);
                lease.ThrowIfStale();

                Songs.Clear();
                foreach (var track in tracks.Tracks)
                    Songs.Add(CreateSong(track.Id, track.Title, track.OwnerName, track.Duration));

                SongsState = AdminLoadState.Ready;
                NotifyVisibleSongs();
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                // The editor was closed.
            }
            catch (Exception)
            {
                // The editor reports the failure in place of the list, as in the WebApp.
                if (!request.IsCancellationRequested && lease.IsCurrent)
                    SongsState = AdminLoadState.Failed;
            }
            finally
            {
                if (ReferenceEquals(_songsRequest, request))
                    _songsRequest = null;
            }
        }

        // Offers the first page of matching catalog songs; searching narrows it down.
        async Task SearchCandidatesAsync(bool debounce, CancellationToken cancellationToken)
        {
            _candidatesRequest?.Cancel();
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _candidatesRequest = request;
            var search = _candidateSearch.Trim();

            try
            {
                if (debounce)
                    await Task.Delay(_searchDelay, _time, request.Token);

                SetCandidatesState(AdminLoadState.Loading);
                var page = await _api.Admin.GetTracksAsync(
                    new AdminTrackQuery(
                        search.Length == 0 ? null : search,
                        OwnerUserIds: [],
                        Genre: null,
                        Status: null,
                        PageNumber: 1,
                        AdminListViewModel<AdminSongRow>.PageSize),
                    request.Token);
                request.Token.ThrowIfCancellationRequested();
                lease.ThrowIfStale();
                _candidates = page.Items
                    .Select(track => CreateSong(track.Id, track.Title, track.OwnerName, track.Duration))
                    .ToArray();
                SetCandidatesState(AdminLoadState.Ready);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                // A newer search replaced this one.
            }
            catch (Exception)
            {
                // The dropdown prompt reports the failure, as in the WebApp.
                if (!request.IsCancellationRequested && lease.IsCurrent)
                    SetCandidatesState(AdminLoadState.Failed);
            }
            finally
            {
                if (ReferenceEquals(_candidatesRequest, request))
                    _candidatesRequest = null;
            }
        }

        AdminCollectionSong CreateSong(Guid id, string title, string artist, double durationSeconds) =>
            new AdminCollectionSong(id, title, artist, durationSeconds)
            {
                RemoveLabel = string.Format(CultureInfo.InvariantCulture, _remove, title, KindName)
            };

        void NotifyVisibleSongs()
        {
            OnPropertyChanged(nameof(VisibleSongs));
            OnPropertyChanged(nameof(HasNoFilterMatches));
        }

        void SetCandidatesState(AdminLoadState state)
        {
            _candidatesState = state;
            AddOptions = BuildAddOptions();
        }

        IReadOnlyList<AdminCollectionSongOption> BuildAddOptions()
        {
            var addable = _candidates.Where(candidate => !Songs.Any(song => song.Id == candidate.Id)).ToArray();
            var prompt = _candidatesState switch
            {
                AdminLoadState.Loading => UiText.SearchingSongs,
                AdminLoadState.Failed => UiText.SongsCouldNotBeLoaded,
                _ => addable.Length > 0 ? UiText.AddASongEllipsis : UiText.NoSongsToAdd
            };
            return [new AdminCollectionSongOption(Song: null, prompt), .. addable.Select(song => new AdminCollectionSongOption(song, song.OptionLabel))];
        }
    }
}
