using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.ViewModels
{
    public sealed class SearchViewModel : ObservableObject
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly Func<Track, TrackViewModel> _createTrack;

        readonly Func<Album, CollectionViewModel> _createAlbum;

        readonly Action<Exception> _reportError;

        readonly Action _clearError;

        string _query = string.Empty;

        string? _selectedGenre;

        bool _isLoading;

        int _runningCount;

        int _trackPage;

        int _albumPage;

        int _userPage;

        bool _hasMoreTracks;

        bool _hasMoreAlbums;

        bool _hasMoreUsers;

        int _searchGeneration;

        string? _committedQuery;

        string? _committedGenre;

        int _trackResultCount;

        int _albumResultCount;

        int _userResultCount;

        public SearchViewModel(
            IMusifyApi api,
            SessionState session,
            Func<Track, TrackViewModel> createTrack,
            Func<Album, CollectionViewModel> createAlbum,
            Action<Exception> reportError,
            Action clearError)
        {
            _api = api;
            _session = session;
            _createTrack = createTrack;
            _createAlbum = createAlbum;
            _reportError = reportError;
            _clearError = clearError;

            SearchCommand = new AsyncRelayCommand(SearchAsync, () => !IsLoading);
            BrowseGenresCommand = new AsyncRelayCommand(LoadGenresAsync, () => !IsLoading);
            SearchUsersCommand = new AsyncRelayCommand(SearchUsersAsync, () => !IsLoading);
            LoadMoreTracksCommand = new AsyncRelayCommand(
                LoadMoreTracksAsync,
                () => !IsLoading && HasMoreTracks);
            LoadMoreAlbumsCommand = new AsyncRelayCommand(
                LoadMoreAlbumsAsync,
                () => !IsLoading && HasMoreAlbums);
            LoadMoreUsersCommand = new AsyncRelayCommand(
                LoadMoreUsersAsync,
                () => !IsLoading && HasMoreUsers);
        }

        public event EventHandler<UserProfileRequestEventArgs>? UserProfileRequested;

        public BatchedObservableCollection<TrackViewModel> Tracks { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> Albums { get; } = [];

        public BatchedObservableCollection<UserSummary> Users { get; } = [];

        public BatchedObservableCollection<PopulatedGenre> Genres { get; } = [];

        public bool HasTracks => Tracks.Count > 0;

        public int TrackResultCount
        {
            get => _trackResultCount;
            private set => SetProperty(ref _trackResultCount, value);
        }

        public int AlbumResultCount
        {
            get => _albumResultCount;
            private set => SetProperty(ref _albumResultCount, value);
        }

        public int UserResultCount
        {
            get => _userResultCount;
            private set => SetProperty(ref _userResultCount, value);
        }

        public bool HasMoreTracks
        {
            get => _hasMoreTracks && IsSearchContextCurrent;
            private set
            {
                if (SetProperty(ref _hasMoreTracks, value))
                {
                    OnPropertyChanged();
                    LoadMoreTracksCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool HasMoreAlbums
        {
            get => _hasMoreAlbums && IsSearchContextCurrent;
            private set
            {
                if (SetProperty(ref _hasMoreAlbums, value))
                {
                    OnPropertyChanged();
                    LoadMoreAlbumsCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool HasMoreUsers
        {
            get => _hasMoreUsers && IsSearchContextCurrent;
            private set
            {
                if (SetProperty(ref _hasMoreUsers, value))
                {
                    OnPropertyChanged();
                    LoadMoreUsersCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public string Query
        {
            get => _query;
            set
            {
                if (SetProperty(ref _query, value))
                    NotifySearchContextChanged();
            }
        }

        public string? SelectedGenre
        {
            get => _selectedGenre;
            set
            {
                if (SetProperty(ref _selectedGenre, value))
                    NotifySearchContextChanged();
            }
        }

        public bool IsSearchContextCurrent => NormalizeQuery(Query) == _committedQuery && SelectedGenre == _committedGenre;

        public bool IsLoading
        {
            get => _isLoading;
            private set
            {
                if (SetProperty(ref _isLoading, value))
                {
                    SearchCommand.NotifyCanExecuteChanged();
                    BrowseGenresCommand.NotifyCanExecuteChanged();
                    SearchUsersCommand.NotifyCanExecuteChanged();
                    LoadMoreTracksCommand.NotifyCanExecuteChanged();
                    LoadMoreAlbumsCommand.NotifyCanExecuteChanged();
                    LoadMoreUsersCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public AsyncRelayCommand SearchCommand { get; }

        public AsyncRelayCommand BrowseGenresCommand { get; }

        public AsyncRelayCommand SearchUsersCommand { get; }

        public AsyncRelayCommand LoadMoreTracksCommand { get; }

        public AsyncRelayCommand LoadMoreAlbumsCommand { get; }

        public AsyncRelayCommand LoadMoreUsersCommand { get; }

        public async Task SearchAsync(CancellationToken cancellationToken)
        {

            var generation = Interlocked.Increment(ref _searchGeneration);
            var query = NormalizeQuery(Query);
            var genre = SelectedGenre;

            await RunAsync(async token =>
            {
                var tracksTask = _api.Tracks.SearchTracksAsync(query, genre, 1, 50, token);
                var albumsTask = _api.Albums.SearchAlbumsAsync(query, 1, 50, token);
                var usersTask = _api.Users.SearchUsersAsync(query, 1, 24, token);
                await Task.WhenAll(tracksTask, albumsTask, usersTask);

                if (generation != Volatile.Read(ref _searchGeneration)
                    || query != NormalizeQuery(Query)
                    || genre != SelectedGenre)
                    return;

                var tracksPage = await tracksTask;
                var albumsPage = await albumsTask;
                var usersPage = await usersTask;

                TrackResultCount = tracksPage.TotalItemCount;
                AlbumResultCount = albumsPage.TotalItemCount;
                UserResultCount = usersPage.TotalItemCount;
                Tracks.ReplaceAll(tracksPage.Items.Select(_createTrack));
                OnPropertyChanged(nameof(HasTracks));
                Albums.ReplaceAll(albumsPage.Items.Select(_createAlbum));
                Users.ReplaceAll(usersPage.Items);

                _trackPage = tracksPage.PageNumber;
                _albumPage = albumsPage.PageNumber;
                _userPage = usersPage.PageNumber;
                _committedQuery = query;
                _committedGenre = genre;
                NotifySearchContextChanged();

                HasMoreTracks = tracksPage.HasNextPage;
                HasMoreAlbums = albumsPage.HasNextPage;
                HasMoreUsers = usersPage.HasNextPage;
            }, cancellationToken);
        }

        public async Task LoadGenresAsync(CancellationToken cancellationToken)
        {

            await RunAsync(async token =>
            {
                var genres = await _api.Tracks.GetPopulatedGenresAsync(token);
                Genres.ReplaceAll(genres);
            }, cancellationToken);
        }

        public Task SearchUsersAsync(CancellationToken cancellationToken) => SearchAsync(cancellationToken);

        public void OpenUserProfile(UserSummary user) =>
            UserProfileRequested?.Invoke(this, new UserProfileRequestEventArgs(user.Id));

        public void InvalidateSessionRequests() => Interlocked.Increment(ref _searchGeneration);

        public void ClearViewerState()
        {
            InvalidateSessionRequests();

            for (var index = 0; index < Users.Count; index++)
                if (Users[index].IsFollowedByViewer)
                    Users[index] = Users[index] with { IsFollowedByViewer = false };
        }

        public async Task LoadMoreTracksAsync(CancellationToken cancellationToken) => await RunAsync(async token =>
        {
            var generation = Volatile.Read(ref _searchGeneration);
            var page = await _api.Tracks.SearchTracksAsync(_committedQuery, _committedGenre, _trackPage + 1, 50, token);

            if (generation != Volatile.Read(ref _searchGeneration) || !IsSearchContextCurrent)
                return;

            Tracks.AppendRange(page.Items.Select(_createTrack));
            OnPropertyChanged(nameof(HasTracks));

            _trackPage = page.PageNumber;
            HasMoreTracks = page.HasNextPage;
        }, cancellationToken);

        public async Task LoadMoreAlbumsAsync(CancellationToken cancellationToken) => await RunAsync(async token =>
        {
            var generation = Volatile.Read(ref _searchGeneration);
            var page = await _api.Albums.SearchAlbumsAsync(_committedQuery, _albumPage + 1, 50, token);

            if (generation != Volatile.Read(ref _searchGeneration) || !IsSearchContextCurrent)
                return;

            Albums.AppendRange(page.Items.Select(_createAlbum));

            _albumPage = page.PageNumber;
            HasMoreAlbums = page.HasNextPage;
        }, cancellationToken);

        public async Task LoadMoreUsersAsync(CancellationToken cancellationToken) => await RunAsync(async token =>
        {
            var generation = Volatile.Read(ref _searchGeneration);
            var page = await _api.Users.SearchUsersAsync(_committedQuery, _userPage + 1, 24, token);

            if (generation != Volatile.Read(ref _searchGeneration) || !IsSearchContextCurrent)
                return;

            Users.AppendRange(page.Items);

            _userPage = page.PageNumber;
            HasMoreUsers = page.HasNextPage;
        }, cancellationToken);

        async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            if (!IsLoading)
                _clearError();

            // A superseded request finishes while its replacement is still running, so loading ends with the last one.
            _runningCount++;
            IsLoading = true;

            using var lease = _session.Capture(requireSignedIn: false, cancellationToken: cancellationToken);
            try
            {
                await action(lease.Token);
                lease.ThrowIfStale();
            }
            catch (OperationCanceledException)
                when (lease.Token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                if (lease.IsCurrent)
                    _reportError(exception);
            }
            finally
            {
                _runningCount--;
                IsLoading = _runningCount > 0;
            }
        }

        void NotifySearchContextChanged()
        {
            OnPropertyChanged(nameof(IsSearchContextCurrent));
            OnPropertyChanged(nameof(HasMoreTracks));
            OnPropertyChanged(nameof(HasMoreAlbums));
            OnPropertyChanged(nameof(HasMoreUsers));
            LoadMoreTracksCommand.NotifyCanExecuteChanged();
            LoadMoreAlbumsCommand.NotifyCanExecuteChanged();
            LoadMoreUsersCommand.NotifyCanExecuteChanged();
        }

        static string? NormalizeQuery(string query) => string.IsNullOrWhiteSpace(query) ? null : query.Trim();
    }
}
