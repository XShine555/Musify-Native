using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Models;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class SearchPage : UserControl
{
    private SearchViewModel? _search;
    private string _category = "all";
    private readonly ObservableCollection<TrackViewModel> _songs = [];
    private readonly ObservableCollection<CollectionViewModel> _albums = [];
    private readonly ObservableCollection<UserSummary> _users = [];

    public SearchPage()
    {
        InitializeComponent();
        SongResults.ItemsSource = _songs;
        AlbumResults.ItemsSource = _albums;
        UserResults.ItemsSource = _users;
        DataContextChanged += (_, _) => BindSearch();
        AttachedToVisualTree += (_, _) => { BindSearch(); UpdateLayoutForWidth(); };
        DetachedFromVisualTree += (_, _) => UnbindSearch();
        SizeChanged += (_, _) => UpdateLayoutForWidth();
        SongResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
        AlbumResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
        UserResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
        ResultsScroll.ScrollChanged += (_, _) => LoadNextPage();
    }

    private void BindSearch()
    {
        UnbindSearch();
        _search = (DataContext as MusifyViewModel)?.Search;
        if (_search is null) return;
        _category = string.IsNullOrWhiteSpace(_search.SelectedGenre) ? "all" : "songs";
        _search.PropertyChanged += OnSearchChanged;
        _search.Tracks.CollectionChanged += OnResultsChanged;
        _search.Albums.CollectionChanged += OnResultsChanged;
        _search.Users.CollectionChanged += OnResultsChanged;
        UpdateView();
    }

    private void UnbindSearch()
    {
        if (_search is null) return;
        _search.PropertyChanged -= OnSearchChanged;
        _search.Tracks.CollectionChanged -= OnResultsChanged;
        _search.Albums.CollectionChanged -= OnResultsChanged;
        _search.Users.CollectionChanged -= OnResultsChanged;
        _search = null;
    }

    private void OnSearchChanged(object? sender, PropertyChangedEventArgs eventArgs) { if (_search?.IsLoading == false) UpdateView(); }
    private void OnResultsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) { if (_search?.IsLoading == false) UpdateView(); }

    private void OnCategoryClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is not Button { Tag: string category } || _search is null) return;
        _category = category;
        if (category == "all" && _search.SelectedGenre is not null)
        {
            _search.SelectedGenre = null;
            _search.SearchCommand.Execute(null);
        }
        ResultsScroll.Offset = default;
        UpdateView();
    }

    private void UpdateView()
    {
        if (_search is null || _search.IsLoading) return;
        var query = _search.Query.Trim();
        var count = _category switch { "songs" => _search.TrackResultCount, "albums" => _search.AlbumResultCount, "users" => _search.UserResultCount, _ => _search.TrackResultCount + _search.AlbumResultCount + _search.UserResultCount };
        ResultsHeader.Title = _category switch { "songs" => "Songs", "albums" => "Albums", "users" => "Users", _ => "Search" };
        ResultsHeader.Subtitle = _category == "all" ? (query.Length > 0 ? $"Results for “{query}”" : string.Empty)
            : $"{CountLabel(count, _category == "users" ? "user" : _category == "albums" ? "album" : "song")} found" +
              (query.Length > 0 ? $" for “{query}”" : !string.IsNullOrWhiteSpace(_search.SelectedGenre) ? $" in {_search.SelectedGenre}" : string.Empty);
        foreach (var button in new[] { AllCategory, SongsCategory, AlbumsCategory, UsersCategory }) button.Classes.Set("active", button.Tag as string == _category);
        SongsCategory.IsVisible = _category == "songs" || _search.TrackResultCount > 0;
        AlbumsCategory.IsVisible = _category == "albums" || _search.AlbumResultCount > 0;
        UsersCategory.IsVisible = _category == "users" || _search.UserResultCount > 0;
        var hasQuery = query.Length > 0 || !string.IsNullOrWhiteSpace(_search.SelectedGenre);
        NoResults.IsVisible = hasQuery && count == 0 && (DataContext as MusifyViewModel)?.HasError != true;
        NoResults.Title = _search.SelectedGenre is { Length: > 0 } genre && _category == "songs" ? $"No songs found for {genre}" : "No results found";
        NoResults.Description = _search.SelectedGenre is not null && _category == "songs" ? "Try another genre or remove the genre filter." : "Try a different search or check your spelling.";
        TopSection.IsVisible = _category == "all" && _search.Tracks.Count > 0;
        TopResultHost.Content = _search.Tracks.FirstOrDefault();
        Replace(_songs, _category == "all" ? _search.Tracks.Skip(1).Take(8) : _category == "songs" ? _search.Tracks : []);
        Replace(_albums, _category == "all" ? _search.Albums.Take(3) : _category == "albums" ? _search.Albums : []);
        Replace(_users, _category == "all" ? _search.Users.Take(3) : _category == "users" ? _search.Users : []);
        SongsSection.IsVisible = _songs.Count > 0;
        AlbumsSection.IsVisible = _albums.Count > 0;
        UsersSection.IsVisible = _users.Count > 0;
        SongsHeading.IsVisible = _category == "all";
        SongCount.Text = CountLabel(_search.TrackResultCount, "song");
        AlbumCount.Text = CountLabel(_search.AlbumResultCount, "album");
        UserCount.Text = CountLabel(_search.UserResultCount, "user");
        UpdateLayoutForWidth();
    }

    private void UpdateLayoutForWidth()
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width;
        var compact = applicationWidth <= 1024;
        PageContent.Margin = compact ? new Thickness(24, 16, 24, 24) : new Thickness(24);
        if (Bounds.Width <= 48) return;
        var available = Math.Max(0, Bounds.Width - 48);
        if (SongResults.ItemsPanelRoot is WrapPanel panel)
        {
            var columns = compact ? 1 : _category == "songs" ? Math.Max(1, Math.Floor((available + 16) / 405)) : 4;
            var width = (available + 16) / columns;
            SongResults.Width = available + 16;
            panel.ItemWidth = width;
            panel.ItemHeight = compact ? 88 : 104;
            foreach (var button in SongResults.GetVisualDescendants().OfType<Button>())
            {
                button.Width = width - 16;
                button.Height = compact ? 72 : 88;
                button.Classes.Set("compact", compact);
            }
            foreach (var grid in SongResults.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Classes.Contains("search-song-layout"))) grid.ColumnDefinitions[0].Width = new GridLength(compact ? 48 : 64);
            foreach (var cover in SongResults.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("search-song-cover"))) cover.Width = cover.Height = compact ? 48 : 64;
        }
        foreach (var card in TopResultHost.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("search-top")))
        {
            card.Classes.Set("compact", compact);
            card.Height = compact ? 148 : 180;
            card.Padding = compact && Bounds.Width <= 400
                ? new Thickness(16)
                : new Thickness(16, 16, compact ? 32 : 32, 16);
        }
        var narrowPhone = compact && Bounds.Width <= 400;
        foreach (var grid in TopResultHost.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Classes.Contains("top-result-layout")))
        {
            grid.ColumnDefinitions[0].Width = new GridLength(compact ? narrowPhone ? 72 : 100 : 140);
            grid.ColumnDefinitions[2].Width = new GridLength(narrowPhone ? 48 : 56);
            grid.ColumnSpacing = compact ? narrowPhone ? 8 : 16 : 24;
        }
        foreach (var cover in TopResultHost.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("top-result-cover"))) cover.Width = cover.Height = compact ? narrowPhone ? 72 : 100 : 140;
        foreach (var button in TopResultHost.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("top-result-play")))
            button.Width = button.Height = narrowPhone ? 48 : 56;
        foreach (var title in TopResultHost.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Classes.Contains("top-result-title"))) { title.FontSize = compact ? narrowPhone ? 24 : 28 : 32; title.LineHeight = compact ? narrowPhone ? 30 : 34 : 42; }
        var albumWidth = compact ? (available - 16) / 2 : 205;
        foreach (var button in AlbumResults.GetVisualDescendants().OfType<Button>())
        {
            button.Width = albumWidth; button.Height = compact ? albumWidth + 77 : 282;
            button.Classes.Set("compact", compact);
        }
        foreach (var cover in AlbumResults.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("search-album-cover"))) cover.Width = cover.Height = albumWidth - 20;
        if (UserResults.ItemsPanelRoot is WrapPanel userPanel)
        {
            var width = (available + 16) / (compact ? 1 : 4);
            UserResults.Width = available + 16;
            userPanel.ItemWidth = width; userPanel.ItemHeight = compact ? 88 : 104;
            foreach (var button in UserResults.GetVisualDescendants().OfType<Button>())
            {
                button.Width = width - 16; button.Height = compact ? 72 : 88;
                button.Classes.Set("compact", compact);
            }
        }
    }

    private void LoadNextPage()
    {
        if (_search is null || _search.IsLoading || ResultsScroll.Extent.Height - ResultsScroll.Viewport.Height - ResultsScroll.Offset.Y > 200) return;
        var command = _category switch { "songs" => _search.LoadMoreTracksCommand, "albums" => _search.LoadMoreAlbumsCommand, "users" => _search.LoadMoreUsersCommand, _ => null };
        if (command?.CanExecute(null) == true) command.Execute(null);
    }

    private static string CountLabel(int count, string singular) => $"{count} {(count == 1 ? singular : singular + "s")}";
    private static void Replace<T>(ObservableCollection<T> destination, IEnumerable<T> source) { destination.Clear(); foreach (var item in source) destination.Add(item); }
}
