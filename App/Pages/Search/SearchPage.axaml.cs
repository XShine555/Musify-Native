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

            if (SongResults.ItemsPanelRoot is WrapPanel panel)
            {
                var columns = compact
                    ? 1
                    : _results?.Category == SearchCategory.Songs ? Math.Max(1, Math.Floor((available + 16) / 405)) : 4;
                var width = (available + 16) / columns;
                SongResults.Width = available + 16;
                panel.ItemWidth = width;
                panel.ItemHeight = songRowHeight + 16;

                foreach (var button in SongResults.GetVisualDescendants().OfType<Button>())
                {
                    button.Width = width - 16;
                    button.Height = songRowHeight;
                    button.Classes.Set("compact", compact);
                }

                foreach (var grid in SongResults
                    .GetVisualDescendants()
                    .OfType<Grid>()
                    .Where(grid => grid.Classes.Contains("search-song-layout")))
                    grid.ColumnDefinitions[0].Width = new GridLength(songCoverSize);

                foreach (var cover in SongResults
                    .GetVisualDescendants()
                    .OfType<Border>()
                    .Where(border => border.Classes.Contains("search-song-cover")))
                    cover.Width = cover.Height = songCoverSize;
            }

            foreach (var card in TopResultHost
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-top")))
            {
                card.Classes.Set("compact", compact);
                card.Height = compact ? 148 : 180;
                card.Padding = new Thickness(16, 16, 32, 16);
            }

            foreach (var grid in TopResultHost
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("top-result-layout")))
            {
                grid.ColumnDefinitions[0].Width = new GridLength(compact ? 100 : 140);
                grid.ColumnDefinitions[2].Width = new GridLength(56);
                grid.ColumnSpacing = compact ? 9 : 24;
            }

            foreach (var cover in TopResultHost
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("top-result-cover")))
                cover.Width = cover.Height = compact ? 100 : 140;

            foreach (var button in TopResultHost
                .GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Classes.Contains("top-result-play")))
                button.Width = button.Height = 56;

            foreach (var title in TopResultHost
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("top-result-title")))
            {
                title.FontSize = compact ? 28 : 32;
                title.LineHeight = compact ? 34 : 42;
            }

            var albumWidth = compact ? (available - 16) / 2 : 205;

            foreach (var button in AlbumResults.GetVisualDescendants().OfType<Button>())
            {
                button.Width = albumWidth;
                button.Height = compact ? albumWidth + 77 : 282;
                button.Classes.Set("compact", compact);
            }

            foreach (var cover in AlbumResults
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-album-cover")))
                cover.Width = cover.Height = albumWidth - 20;

            if (UserResults.ItemsPanelRoot is WrapPanel userPanel)
            {
                var width = (available + 16) / (compact ? 1 : 4);
                UserResults.Width = available + 16;
                userPanel.ItemWidth = width;
                userPanel.ItemHeight = compact ? 88 : 104;

                foreach (var button in UserResults.GetVisualDescendants().OfType<Button>())
                {
                    button.Width = width - 16;
                    button.Height = compact ? 72 : 88;
                    button.Classes.Set("compact", compact);
                }
            }

            return IsPanelReady(SongResults) && IsPanelReady(UserResults);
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
