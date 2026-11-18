using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Models.Users;
using Native.Core.Shared;
using Native.Core.ViewModels;

namespace Native.Core.Features.Search
{
    /// <summary>
    /// The search results page state: the selected category, the lists shown for it, the header and counts, and the
    /// empty-state text. Recomputed whenever the search result changes and is not loading.
    /// </summary>
    public sealed class SearchResultsViewModel : ObservableObject, IDisposable
    {
        private readonly SearchViewModel _search;

        private readonly Func<bool> _hasError;

        private string _category = "all";

        private string _headerTitle = "Search";

        private string _headerSubtitle = string.Empty;

        private string _songCountText = string.Empty;

        private string _albumCountText = string.Empty;

        private string _userCountText = string.Empty;

        private string _noResultsTitle = "No results found";

        private string _noResultsDescription = "Try a different search or check your spelling.";

        private bool _noResultsVisible;

        private bool _topSectionVisible;

        private bool _songsSectionVisible;

        private bool _albumsSectionVisible;

        private bool _usersSectionVisible;

        private bool _songsHeadingVisible;

        private bool _songsCategoryVisible;

        private bool _albumsCategoryVisible;

        private bool _usersCategoryVisible;

        private TrackViewModel? _topResult;

        public SearchResultsViewModel(SearchViewModel search, Func<bool> hasError)
        {
            _search = search;
            _hasError = hasError;
            _category = string.IsNullOrWhiteSpace(search.SelectedGenre) ? "all" : "songs";

            search.PropertyChanged += OnSearchChanged;
            search.Tracks.CollectionChanged += OnResultsChanged;
            search.Albums.CollectionChanged += OnResultsChanged;
            search.Users.CollectionChanged += OnResultsChanged;

            Refresh();
        }

        /// <summary>"all", "songs", "albums" or "users".</summary>
        public string Category => _category;

        public bool IsAllCategory => _category == "all";

        public ObservableCollection<TrackViewModel> Songs { get; } = [];

        public ObservableCollection<CollectionViewModel> Albums { get; } = [];

        public ObservableCollection<UserSummary> Users { get; } = [];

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

        /// <summary>Selects a category. Choosing "All" after a genre browse clears the genre and reruns the search.</summary>
        public void SelectCategory(string category)
        {
            _category = category;
            if (category == "all" && _search.SelectedGenre is not null)
            {
                _search.SelectedGenre = null;
                _search.SearchCommand.Execute(null);
            }

            OnPropertyChanged(nameof(Category));
            OnPropertyChanged(nameof(IsAllCategory));
            Refresh();
        }

        /// <summary>Loads the next page for the selected category, when the viewer is near the end of the list.</summary>
        public void LoadNextPage()
        {
            if (_search.IsLoading)
                return;

            var command = _category switch
            {
                "songs" => _search.LoadMoreTracksCommand,
                "albums" => _search.LoadMoreAlbumsCommand,
                "users" => _search.LoadMoreUsersCommand,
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
        }

        private void OnSearchChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (!_search.IsLoading)
                Refresh();
        }

        private void OnResultsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
        {
            if (!_search.IsLoading)
                Refresh();
        }

        private void Refresh()
        {
            if (_search.IsLoading)
                return;

            var query = _search.Query.Trim();
            var category = _category;

            var count = category switch
            {
                "songs" => _search.TrackResultCount,
                "albums" => _search.AlbumResultCount,
                "users" => _search.UserResultCount,
                _ => _search.TrackResultCount + _search.AlbumResultCount + _search.UserResultCount,
            };

            HeaderTitle = category switch { "songs" => "Songs", "albums" => "Albums", "users" => "Users", _ => "Search" };
            HeaderSubtitle = category == "all"
                ? (query.Length > 0 ? $"Results for “{query}”" : string.Empty)
                : $"{CountLabel(count, category == "users" ? "user" : category == "albums" ? "album" : "song")} found"
                    + (query.Length > 0
                        ? $" for “{query}”"
                        : !string.IsNullOrWhiteSpace(_search.SelectedGenre)
                            ? $" in {_search.SelectedGenre}"
                            : string.Empty);

            SongsCategoryVisible = category == "songs" || _search.TrackResultCount > 0;
            AlbumsCategoryVisible = category == "albums" || _search.AlbumResultCount > 0;
            UsersCategoryVisible = category == "users" || _search.UserResultCount > 0;
            var hasQuery = query.Length > 0 || !string.IsNullOrWhiteSpace(_search.SelectedGenre);
            NoResultsVisible = hasQuery && count == 0 && !_hasError();

            NoResultsTitle = _search.SelectedGenre is { Length: > 0 } genre && category == "songs"
                ? $"No songs found for {genre}"
                : "No results found";
            NoResultsDescription = _search.SelectedGenre is not null && category == "songs"
                ? "Try another genre or remove the genre filter."
                : "Try a different search or check your spelling.";

            TopSectionVisible = category == "all" && _search.Tracks.Count > 0;
            TopResult = _search.Tracks.FirstOrDefault();
            Native.Core.Shared.CollectionExtensions.Replace(
                Songs,
                category == "all" ? _search.Tracks.Skip(1).Take(8) : category == "songs" ? _search.Tracks : []);
            Native.Core.Shared.CollectionExtensions.Replace(
                Albums,
                category == "all" ? _search.Albums.Take(3) : category == "albums" ? _search.Albums : []);
            Native.Core.Shared.CollectionExtensions.Replace(
                Users,
                category == "all" ? _search.Users.Take(3) : category == "users" ? _search.Users : []);

            SongsSectionVisible = Songs.Count > 0;
            AlbumsSectionVisible = Albums.Count > 0;
            UsersSectionVisible = Users.Count > 0;
            SongsHeadingVisible = category == "all";

            SongCountText = CountLabel(_search.TrackResultCount, "song");
            AlbumCountText = CountLabel(_search.AlbumResultCount, "album");
            UserCountText = CountLabel(_search.UserResultCount, "user");
        }

        private static string CountLabel(int count, string singular) =>
            $"{count} {(count == 1 ? singular : singular + "s")}";
    }
}
