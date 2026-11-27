using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;

namespace Musify.Native.Core.ViewModels
{
    // A single-genre filter whose menu can be searched, as the WebApp genre filters.
    public sealed partial class GenreFilterViewModel : ObservableObject
    {
        IReadOnlyList<string> _genres = [];

        string? _selected;

        string _searchText = string.Empty;

        public GenreFilterViewModel() => Options = BuildOptions();

        public event EventHandler? SelectionChanged;

        [ObservableProperty]
        public partial IReadOnlyList<DropdownOption> Options { get; private set; }

        // The trigger keeps the chosen genre even while the search hides its option.
        public string DisplayText => _selected == null ? UiText.AllGenres : GenreNames.DisplayName(_selected);

        public string? Selected
        {
            get => _selected;
            set
            {
                if (!SetProperty(ref _selected, value))
                    return;

                OnPropertyChanged(nameof(DisplayText));
                Options = BuildOptions();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    Options = BuildOptions();
            }
        }

        public void SetGenres(IEnumerable<string> genres)
        {
            var distinct = genres.Distinct(StringComparer.Ordinal).ToArray();
            if (distinct.SequenceEqual(_genres))
                return;

            _genres = distinct;
            Options = BuildOptions();
        }

        public void Reset()
        {
            SetProperty(ref _searchText, string.Empty, nameof(SearchText));
            if (SetProperty(ref _selected, null, nameof(Selected)))
                OnPropertyChanged(nameof(DisplayText));

            Options = BuildOptions();
        }

        [RelayCommand]
        void Choose(DropdownOption? option)
        {
            if (option == null || !option.IsEnabled)
                return;

            Selected = option.Value;
        }

        IReadOnlyList<DropdownOption> BuildOptions()
        {
            var genres = _genres
                .Select(genre => new DropdownOption(
                    genre,
                    GenreNames.DisplayName(genre),
                    IsEnabled: true,
                    IsSelected: genre == _selected))
                .ToArray();
            var allGenres = new DropdownOption(Value: null, UiText.AllGenres, IsEnabled: true, IsSelected: _selected == null);
            if (genres.Length == 0)
                return [allGenres];

            return [allGenres, .. DropdownSearch.Filter(genres, _searchText, UiText.NoGenresMatchThisSearch)];
        }
    }
}
