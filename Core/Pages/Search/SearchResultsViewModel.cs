using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Search
{
    public sealed class SearchResultsViewModel : ObservableObject, IDisposable
    {
        static readonly CompositeFormat _resultsForQuery = CompositeFormat.Parse(UiText.SearchResultsFor);

        readonly SearchViewModel _search;

        readonly IErrorReporter _errors;

        SearchCategory _category = SearchCategory.All;

        string _headerTitle = UiText.Search;

        string _headerSubtitle = string.Empty;

        string _songCountText = string.Empty;

        string _albumCountText = string.Empty;

        string _userCountText = string.Empty;

        string _noResultsTitle = UiText.NoResultsFound;

        string _noResultsDescription = UiText.NoResultsHint;

        bool _noResultsVisible;

        bool _topSectionVisible;

        bool _songsSectionVisible;

        bool _albumsSectionVisible;

        bool _usersSectionVisible;

        bool _songsHeadingVisible;

        bool _allCategoryVisible = true;

        bool _songsCategoryVisible;

        bool _albumsCategoryVisible;

        bool _usersCategoryVisible;

        TrackViewModel? _topResult;

        public SearchResultsViewModel(SearchViewModel search, IErrorReporter errors)
        {
            _search = search;
            _errors = errors;
            _category = string.IsNullOrWhiteSpace(search.SelectedGenre) ? SearchCategory.All : SearchCategory.Songs;

            search.PropertyChanged += OnSearchChanged;
            search.Tracks.CollectionChanged += OnResultsChanged;
            search.Albums.CollectionChanged += OnResultsChanged;
            search.Users.CollectionChanged += OnResultsChanged;
            search.LoadMoreTracksCommand.PropertyChanged += OnPaginationChanged;
            search.LoadMoreAlbumsCommand.PropertyChanged += OnPaginationChanged;
            search.LoadMoreUsersCommand.PropertyChanged += OnPaginationChanged;
            SelectCategoryCommand = new RelayCommand<SearchCategory>(SelectCategory);

            Refresh();
        }

        public IRelayCommand<SearchCategory> SelectCategoryCommand { get; }

        public SearchCategory Category => _category;

        public bool IsLoadingMoreSongs =>
            _category == SearchCategory.Songs && _search.LoadMoreTracksCommand.IsRunning;

        public bool IsLoadingMoreUsers =>
            _category == SearchCategory.Users && _search.LoadMoreUsersCommand.IsRunning;

        public bool IsLoadingOverview => IsLoadingInitial && _category == SearchCategory.All;

        public bool IsLoadingSongs => IsLoadingInitial && _category == SearchCategory.Songs;

        public bool IsLoadingUsers => IsLoadingInitial && _category == SearchCategory.Users;

        public bool IsLoadingInitial => _search.IsLoading
            && !_search.LoadMoreTracksCommand.IsRunning
            && !_search.LoadMoreAlbumsCommand.IsRunning
            && !_search.LoadMoreUsersCommand.IsRunning;

        public bool IsAllCategory => _category == SearchCategory.All;

        public bool IsSongsCategory => _category == SearchCategory.Songs;

        public BatchedObservableCollection<TrackViewModel> Songs { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> Albums { get; } = [];

        public BatchedObservableCollection<UserSummary> Users { get; } = [];

        public TrackViewModel? TopResult
        {
            get => _topResult;
            private set => SetProperty(ref _topResult, value);
        }

        public string HeaderTitle
        {
            get => _headerTitle;
            private set => SetProperty(ref _headerTitle, value);
        }

        public string HeaderSubtitle
        {
            get => _headerSubtitle;
            private set => SetProperty(ref _headerSubtitle, value);
        }

        public string SongCountText
        {
            get => _songCountText;
            private set => SetProperty(ref _songCountText, value);
        }

        public string AlbumCountText
        {
            get => _albumCountText;
            private set => SetProperty(ref _albumCountText, value);
        }

        public string UserCountText
        {
            get => _userCountText;
            private set => SetProperty(ref _userCountText, value);
        }

        public string NoResultsTitle
        {
            get => _noResultsTitle;
            private set => SetProperty(ref _noResultsTitle, value);
        }

        public string NoResultsDescription
        {
            get => _noResultsDescription;
            private set => SetProperty(ref _noResultsDescription, value);
        }

        public bool NoResultsVisible
        {
            get => _noResultsVisible;
            private set => SetProperty(ref _noResultsVisible, value);
        }

        public bool TopSectionVisible
        {
            get => _topSectionVisible;
            private set => SetProperty(ref _topSectionVisible, value);
        }

        public bool SongsSectionVisible
        {
            get => _songsSectionVisible;
            private set => SetProperty(ref _songsSectionVisible, value);
        }

        public bool AlbumsSectionVisible
        {
            get => _albumsSectionVisible;
            private set => SetProperty(ref _albumsSectionVisible, value);
        }

        public bool UsersSectionVisible
        {
            get => _usersSectionVisible;
            private set => SetProperty(ref _usersSectionVisible, value);
        }

        public bool SongsHeadingVisible
        {
            get => _songsHeadingVisible;
            private set => SetProperty(ref _songsHeadingVisible, value);
        }

        public bool AllCategoryVisible
        {
            get => _allCategoryVisible;
            private set => SetProperty(ref _allCategoryVisible, value);
        }

        public bool SongsCategoryVisible
        {
            get => _songsCategoryVisible;
            private set => SetProperty(ref _songsCategoryVisible, value);
        }

        public bool AlbumsCategoryVisible
        {
            get => _albumsCategoryVisible;
            private set => SetProperty(ref _albumsCategoryVisible, value);
        }

        public bool UsersCategoryVisible
        {
            get => _usersCategoryVisible;
            private set => SetProperty(ref _usersCategoryVisible, value);
        }

        public void SelectCategory(SearchCategory category)
        {
            _category = category;
            if (category == SearchCategory.All && _search.SelectedGenre != null)
            {
                _search.SelectedGenre = null;
                _search.SearchCommand.Execute(null);
            }

            OnPropertyChanged(nameof(Category));
            NotifyLoadingState();
            OnPropertyChanged(nameof(IsAllCategory));
            OnPropertyChanged(nameof(IsSongsCategory));
            Refresh();
        }

        public void LoadNextPage()
        {
            if (_search.IsLoading)
                return;

            var command = _category switch
            {
                SearchCategory.Songs => _search.LoadMoreTracksCommand,
                SearchCategory.Albums => _search.LoadMoreAlbumsCommand,
                SearchCategory.Users => _search.LoadMoreUsersCommand,
                _ => null
            };

            if (command?.CanExecute(null) == true)
                command.Execute(null);
        }

        public void Dispose()
        {
            _search.PropertyChanged -= OnSearchChanged;
            _search.Tracks.CollectionChanged -= OnResultsChanged;
            _search.Albums.CollectionChanged -= OnResultsChanged;
            _search.Users.CollectionChanged -= OnResultsChanged;
            _search.LoadMoreTracksCommand.PropertyChanged -= OnPaginationChanged;
            _search.LoadMoreAlbumsCommand.PropertyChanged -= OnPaginationChanged;
            _search.LoadMoreUsersCommand.PropertyChanged -= OnPaginationChanged;
        }

        void OnSearchChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(SearchViewModel.IsLoading))
                NotifyLoadingState();

            if (!_search.IsLoading)
                Refresh();
        }

        void OnPaginationChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
                NotifyLoadingState();
        }

        void NotifyLoadingState()
        {
            OnPropertyChanged(nameof(IsLoadingMoreSongs));
            OnPropertyChanged(nameof(IsLoadingMoreUsers));
            OnPropertyChanged(nameof(IsLoadingInitial));
            OnPropertyChanged(nameof(IsLoadingOverview));
            OnPropertyChanged(nameof(IsLoadingSongs));
            OnPropertyChanged(nameof(IsLoadingUsers));
        }

        void OnResultsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
        {
            if (!_search.IsLoading)
                Refresh();
        }

        void Refresh()
        {
            if (_search.IsLoading)
                return;

            var query = _search.Query.Trim();
            var allCount = _search.TrackResultCount + _search.AlbumResultCount + _search.UserResultCount;

            if (_category != SearchCategory.All
                && string.IsNullOrWhiteSpace(_search.SelectedGenre)
                && CategoryCount(_category) == 0)
            {
                _category = SearchCategory.All;
                OnPropertyChanged(nameof(Category));
                OnPropertyChanged(nameof(IsAllCategory));
                OnPropertyChanged(nameof(IsSongsCategory));
                NotifyLoadingState();
            }

            var category = _category;
            var count = category == SearchCategory.All ? allCount : CategoryCount(category);

            HeaderTitle = category switch
            {
                SearchCategory.Songs => UiText.Songs,
                SearchCategory.Albums => UiText.Albums,
                SearchCategory.Users => UiText.Users,
                _ => UiText.Search
            };
            HeaderSubtitle = CreateHeaderSubtitle(category, query, count);

            AllCategoryVisible = allCount > 0;
            SongsCategoryVisible = category == SearchCategory.Songs || _search.TrackResultCount > 0;
            AlbumsCategoryVisible = category == SearchCategory.Albums || _search.AlbumResultCount > 0;
            UsersCategoryVisible = category == SearchCategory.Users || _search.UserResultCount > 0;
            var hasQuery = query.Length > 0 || !string.IsNullOrWhiteSpace(_search.SelectedGenre);
            NoResultsVisible = hasQuery && count == 0 && !_errors.HasError;

            NoResultsTitle = !string.IsNullOrEmpty(_search.SelectedGenre) && category == SearchCategory.Songs
                ? UiTextFormatter.Format(UiText.NoSongsFoundForGenreFormat, _search.SelectedGenre)
                : UiText.NoResultsFound;
            NoResultsDescription = _search.SelectedGenre != null && category == SearchCategory.Songs
                ? UiText.NoGenreResultsHint
                : UiText.NoResultsHint;

            TopSectionVisible = category == SearchCategory.All && _search.Tracks.Count > 0;
            TopResult = _search.Tracks.FirstOrDefault();
            UpdateResults(
                Songs,
                category == SearchCategory.All
                    ? _search.Tracks.Skip(1).Take(8)
                    : category == SearchCategory.Songs ? _search.Tracks : []);
            UpdateResults(
                Albums,
                category == SearchCategory.All
                    ? _search.Albums.Take(3)
                    : category == SearchCategory.Albums ? _search.Albums : []);
            UpdateResults(
                Users,
                category == SearchCategory.All
                    ? _search.Users.Take(3)
                    : category == SearchCategory.Users ? _search.Users : []);

            SongsSectionVisible = Songs.Count > 0;
            AlbumsSectionVisible = Albums.Count > 0;
            UsersSectionVisible = Users.Count > 0;
            SongsHeadingVisible = category == SearchCategory.All;

            SongCountText = CountLabel(SearchCategory.Songs, _search.TrackResultCount);
            AlbumCountText = CountLabel(SearchCategory.Albums, _search.AlbumResultCount);
            UserCountText = CountLabel(SearchCategory.Users, _search.UserResultCount);
        }

        int CategoryCount(SearchCategory category) => category switch
        {
            SearchCategory.Songs => _search.TrackResultCount,
            SearchCategory.Albums => _search.AlbumResultCount,
            SearchCategory.Users => _search.UserResultCount,
            _ => 0
        };

        string CreateHeaderSubtitle(SearchCategory category, string query, int count)
        {
            if (category == SearchCategory.All)
                return query.Length > 0 ? string.Format(CultureInfo.CurrentCulture, _resultsForQuery, query) : UiText.SearchSubtitle;

            var countLabel = CountLabel(category, count);

            if (query.Length > 0)
                return UiTextFormatter.Format(UiText.CountFoundForQueryFormat, countLabel, query);

            if (!string.IsNullOrWhiteSpace(_search.SelectedGenre))
                return UiTextFormatter.Format(UiText.CountFoundInGenreFormat, countLabel, _search.SelectedGenre);

            return UiTextFormatter.Format(UiText.CountFoundFormat, countLabel);
        }

        static void UpdateResults<T>(BatchedObservableCollection<T> displayed, IEnumerable<T> results)
        {
            if (displayed.SequenceEqual(results.Take(displayed.Count)))
                displayed.AppendRange(results.Skip(displayed.Count));
            else
                displayed.ReplaceAll(results);
        }

        static string CountLabel(SearchCategory category, int count) => category switch
        {
            SearchCategory.Users => UiTextFormatter.Count(count, UiText.UserCountSingularFormat, UiText.UserCountFormat),
            SearchCategory.Albums => UiTextFormatter.Count(count, UiText.AlbumCountSingularFormat, UiText.AlbumCountFormat),
            _ => UiTextFormatter.Count(count, UiText.SongCountSingularFormat, UiText.SongCountFormat)
        };
    }
}
