using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Native.Core.Features.Search;
using Native.Core.ViewModels;

namespace Native.Features.Search
{
    public partial class SearchPage : UserControl
    {
        SearchResultsViewModel? _results;

        public SearchPage()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => BindResults();
            AttachedToVisualTree += (_, _) =>
            {
                BindResults();
                UpdateLayoutForWidth();
            };
            DetachedFromVisualTree += (_, _) => UnbindResults();
            SizeChanged += (_, _) => UpdateLayoutForWidth();
            SongResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
            AlbumResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
            UserResults.LayoutUpdated += (_, _) => UpdateLayoutForWidth();
            ResultsScroll.ScrollChanged += (_, _) => LoadNextPage();
        }

        void BindResults()
        {
            UnbindResults();
            _results = (DataContext as MusifyViewModel)?.Results;

            if (_results == null)
                return;

            _results.PropertyChanged += OnResultsChanged;
            UpdateCategoryButtons();
            UpdateLayoutForWidth();
        }

        void UnbindResults()
        {
            if (_results != null)
                _results.PropertyChanged -= OnResultsChanged;
            _results = null;
        }

        void OnResultsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            UpdateCategoryButtons();
            UpdateLayoutForWidth();
        }

        void UpdateCategoryButtons()
        {
            if (_results == null)
                return;

            foreach (var button in new[] { AllCategory, SongsCategory, AlbumsCategory, UsersCategory })
                button.Classes.Set("active", button.Tag as string == _results.Category);
        }

        void OnCategoryClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var category = (sender as Button)?.Tag as string;
            if (category == null || _results == null)
                return;

            _results.SelectCategory(category);
            ResultsScroll.Offset = default;
        }

        void UpdateLayoutForWidth()
        {
            var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width
                ?? Bounds.Width;
            var compact = applicationWidth <= 1024;
            PageContent.Margin = compact ? new Thickness(24, 16, 24, 24) : new Thickness(24);

            if (Bounds.Width <= 48)
                return;

            var available = Math.Max(0, Bounds.Width - 48);

            var panel = SongResults.ItemsPanelRoot as WrapPanel;
            if (panel != null)
            {
                var columns = compact
                    ? 1
                    : _results?.Category == "songs" ? Math.Max(1, Math.Floor((available + 16) / 405)) : 4;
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

                foreach (var grid in SongResults
                    .GetVisualDescendants()
                    .OfType<Grid>()
                    .Where(grid => grid.Classes.Contains("search-song-layout")))
                    grid.ColumnDefinitions[0].Width = new GridLength(compact ? 48 : 64);

                foreach (var cover in SongResults
                    .GetVisualDescendants()
                    .OfType<Border>()
                    .Where(border => border.Classes.Contains("search-song-cover")))
                    cover.Width = cover.Height = compact ? 48 : 64;
            }

            foreach (var card in TopResultHost
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("search-top")))
            {
                card.Classes.Set("compact", compact);
                card.Height = compact ? 148 : 180;
                card.Padding = compact && Bounds.Width <= 400
                    ? new Thickness(16)
                    : new Thickness(16, 16, compact ? 32 : 32, 16);
            }

            var narrowPhone = compact && Bounds.Width <= 400;

            foreach (var grid in TopResultHost
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("top-result-layout")))
            {
                grid.ColumnDefinitions[0].Width = new GridLength(compact ? narrowPhone ? 72 : 100 : 140);
                grid.ColumnDefinitions[2].Width = new GridLength(narrowPhone ? 48 : 56);
                grid.ColumnSpacing = compact ? narrowPhone ? 8 : 16 : 24;
            }

            foreach (var cover in TopResultHost
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("top-result-cover")))
                cover.Width = cover.Height = compact ? narrowPhone ? 72 : 100 : 140;

            foreach (var button in TopResultHost
                .GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Classes.Contains("top-result-play")))
                button.Width = button.Height = narrowPhone ? 48 : 56;

            foreach (var title in TopResultHost
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(text => text.Classes.Contains("top-result-title")))
            {
                title.FontSize = compact ? narrowPhone ? 24 : 28 : 32;
                title.LineHeight = compact ? narrowPhone ? 30 : 34 : 42;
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

            var userPanel = UserResults.ItemsPanelRoot as WrapPanel;
            if (userPanel != null)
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
        }

        void LoadNextPage()
        {
            if (_results == null
                || ResultsScroll.Extent.Height - ResultsScroll.Viewport.Height - ResultsScroll.Offset.Y > 200)
                return;

            _results.LoadNextPage();
        }
    }
}
