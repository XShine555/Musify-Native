using System.ComponentModel;
using Avalonia.Controls;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Search
{
    public partial class SearchPage : View<MusifyViewModel>
    {
        const double LoadMoreDistance = 200;

        SearchResultsViewModel? _results;

        public SearchPage()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => BindResults();
            AttachedToVisualTree += (_, _) => BindResults();
            DetachedFromVisualTree += (_, _) => UnbindResults();
            ResultsScroll.ScrollChanged += (_, _) => LoadNextPage();
        }

        void BindResults()
        {
            UnbindResults();
            _results = ViewModel?.Results;

            if (_results == null)
                return;

            _results.PropertyChanged += OnResultsChanged;
            UpdateCategoryButtons();
        }

        void UnbindResults()
        {
            if (_results != null)
                _results.PropertyChanged -= OnResultsChanged;
            _results = null;
        }

        void OnResultsChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(SearchResultsViewModel.Category))
                ResultsScroll.Offset = default;

            UpdateCategoryButtons();
        }

        void UpdateCategoryButtons()
        {
            if (_results == null)
                return;

            SetCategoryActive(AllCategory, SearchCategory.All, _results.Category);
            SetCategoryActive(SongsCategory, SearchCategory.Songs, _results.Category);
            SetCategoryActive(AlbumsCategory, SearchCategory.Albums, _results.Category);
            SetCategoryActive(UsersCategory, SearchCategory.Users, _results.Category);
        }

        static void SetCategoryActive(Button button, SearchCategory category, SearchCategory selectedCategory) =>
            button.Classes.Set("active", category == selectedCategory);

        void LoadNextPage()
        {
            if (_results == null
                || ResultsScroll.Extent.Height - ResultsScroll.Viewport.Height - ResultsScroll.Offset.Y > LoadMoreDistance)
                return;

            _results.LoadNextPage();
        }
    }
}
