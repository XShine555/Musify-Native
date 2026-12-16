using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Search
{
    public partial class SearchPage : View<MusifyViewModel>
    {
        SearchResultsViewModel? _results;

        // Layout runs after every layout pass of the window, so the result lists are only walked again after their
        // inputs changed. The flag stays set until every visible list could be measured.
        bool _isLayoutStale = true;

        readonly ItemsControl[] _songLists;

        readonly ItemsControl[] _albumLists;

        readonly ItemsControl[] _userLists;

        public SearchPage()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => BindResults();
            AttachedToVisualTree += (_, _) =>
            {
                BindResults();
                RequestLayout();
            };
            DetachedFromVisualTree += (_, _) => UnbindResults();
            SizeChanged += (_, _) => RequestLayout();
            SongResults.ContainerPrepared += (_, _) => _isLayoutStale = true;
            AlbumResults.ContainerPrepared += (_, _) => _isLayoutStale = true;
            UserResults.ContainerPrepared += (_, _) => _isLayoutStale = true;
            TopResultHost.PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.Property == ContentControl.ContentProperty)
                    _isLayoutStale = true;
            };

            SongResults.LayoutUpdated += (_, _) => ApplyStaleLayout();
            AlbumResults.LayoutUpdated += (_, _) => ApplyStaleLayout();
            UserResults.LayoutUpdated += (_, _) => ApplyStaleLayout();

            // The skeleton cards take the same sizes as the loaded ones.
            _songLists = [SongResults, OverviewSongSkeletons, SongSkeletons, MoreSongSkeletons];
            _albumLists = [AlbumResults, OverviewAlbumSkeletons];
            _userLists = [UserResults, OverviewUserSkeletons, UserSkeletons, MoreUserSkeletons];
            foreach (var skeleton in _songLists.Skip(1).Concat(_albumLists.Skip(1)).Concat(_userLists.Skip(1)))
            {
                skeleton.ContainerPrepared += (_, _) => _isLayoutStale = true;
                skeleton.LayoutUpdated += (_, _) => ApplyStaleLayout();
            }

            ResultsScroll.ScrollChanged += (_, _) => LoadNextPage();
        }

        void RequestLayout()
        {
            _isLayoutStale = true;
            UpdateLayoutForWidth();
        }

        void ApplyStaleLayout()
        {
            if (_isLayoutStale)
                _isLayoutStale = !UpdateLayoutForWidth();
        }

        void BindResults()
        {
            UnbindResults();
            _results = ViewModel?.Results;

            if (_results == null)
                return;

            _results.PropertyChanged += OnResultsChanged;
            UpdateCategoryButtons();
            RequestLayout();
        }

        void UnbindResults()
        {
            if (_results != null)
                _results.PropertyChanged -= OnResultsChanged;
            _results = null;
        }

        void OnResultsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(SearchResultsViewModel.Category))
                ResultsScroll.Offset = default;

            UpdateCategoryButtons();
            RequestLayout();
        }

        void UpdateCategoryButtons()
        {
            if (_results == null)
                return;

            SetCategoryActive(AllCategory, SearchCategory.All, _results.Category);
            SetCategoryActive(SongsCategory, SearchCategory.Songs, _results.Category);
            SetCategoryActive(AlbumsCategory, SearchCategory.Albums, _results.Category);
            SetCategoryActive(UsersCategory, SearchCategory.Users, _results.Category);
            SearchFilters.Classes.Set("songs-category", _results.Category == SearchCategory.Songs);
        }

        static void SetCategoryActive(Button button, SearchCategory category, SearchCategory selectedCategory) =>
            button.Classes.Set("active", category == selectedCategory);

        bool UpdateLayoutForWidth()
        {
            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width
                ?? Bounds.Width;
            var compact = applicationWidth <= 1024;
            var horizontalMargin = PageContent.Margin.Left + PageContent.Margin.Right;

            if (Bounds.Width <= horizontalMargin)
                return false;

            var available = Math.Max(0, Bounds.Width - horizontalMargin);

            // The web song category list keeps 88 px rows with 64 px covers up to 1024 px; the overview uses 72 and 48.
            var largeCompactSongs = compact && _results?.Category == SearchCategory.Songs;
            var songRowHeight = compact && !largeCompactSongs ? 72 : 88;
            var songCoverSize = compact && !largeCompactSongs ? 48 : 64;

            foreach (var list in _songLists)
                LayoutSongCards(list, available, compact, songRowHeight, songCoverSize);

            foreach (var card in PageContent
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-top")))
            {
                card.Classes.Set("compact", compact);
                card.Height = compact ? 148 : 180;
                card.Padding = new Thickness(16, 16, 32, 16);
            }

            foreach (var grid in PageContent
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("top-result-layout")))
            {
                grid.ColumnDefinitions[0].Width = new GridLength(compact ? 100 : 140);
                grid.ColumnDefinitions[2].Width = new GridLength(56);
                grid.ColumnSpacing = compact ? 9 : 24;
            }

            foreach (var cover in PageContent
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("top-result-cover")))
                cover.Width = cover.Height = compact ? 100 : 140;

            foreach (var button in PageContent
                .GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Classes.Contains("top-result-play")))
                button.Width = button.Height = 56;

            foreach (var title in PageContent
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("top-result-title")))
            {
                title.FontSize = compact ? 28 : 32;
                title.LineHeight = compact ? 34 : 42;
            }

            foreach (var list in _albumLists)
                LayoutAlbumCards(list, available, compact);

            foreach (var list in _userLists)
                LayoutUserCards(list, available, compact);

            return _songLists.All(IsPanelReady) && _userLists.All(IsPanelReady);
        }

        void LayoutSongCards(ItemsControl list, double available, bool compact, double rowHeight, double coverSize)
        {
            if (list.ItemsPanelRoot is not WrapPanel panel)
                return;

            var columns = compact
                ? 1
                : _results?.Category == SearchCategory.Songs ? Math.Max(1, Math.Floor((available + 16) / 405)) : 4;
            var width = (available + 16) / columns;
            list.Width = available + 16;
            panel.ItemWidth = width;
            panel.ItemHeight = rowHeight + 16;

            foreach (var button in list.GetVisualDescendants().OfType<Button>())
            {
                button.Width = width - 16;
                button.Height = rowHeight;
                button.Classes.Set("compact", compact);
            }

            foreach (var grid in list
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("search-song-layout")))
                grid.ColumnDefinitions[0].Width = new GridLength(coverSize);

            foreach (var cover in list
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-song-cover")))
                cover.Width = cover.Height = coverSize;
        }

        static void LayoutAlbumCards(ItemsControl list, double available, bool compact)
        {
            var albumWidth = compact ? (available - 16) / 2 : 205;

            foreach (var button in list.GetVisualDescendants().OfType<Button>())
            {
                button.Width = albumWidth;
                button.Height = compact ? albumWidth + 77 : 282;
                button.Classes.Set("compact", compact);
            }

            foreach (var cover in list
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-album-cover")))
                cover.Width = cover.Height = albumWidth - 20;
        }

        static void LayoutUserCards(ItemsControl list, double available, bool compact)
        {
            if (list.ItemsPanelRoot is not WrapPanel panel)
                return;

            var width = (available + 16) / (compact ? 1 : 4);
            list.Width = available + 16;
            panel.ItemWidth = width;
            panel.ItemHeight = compact ? 88 : 104;

            foreach (var button in list.GetVisualDescendants().OfType<Button>())
            {
                button.Width = width - 16;
                button.Height = compact ? 72 : 88;
                button.Classes.Set("compact", compact);
            }
        }

        static bool IsPanelReady(ItemsControl items) => !items.IsEffectivelyVisible || items.ItemsPanelRoot is WrapPanel;

        void LoadNextPage()
        {
            if (_results == null
                || ResultsScroll.Extent.Height - ResultsScroll.Viewport.Height - ResultsScroll.Offset.Y > 200)
                return;

            _results.LoadNextPage();
        }
    }
}
