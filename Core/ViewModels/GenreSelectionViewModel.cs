using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class GenreSelectionViewModel : ObservableObject
    {
        [ObservableProperty]
        public partial IReadOnlyList<GenreOptionViewModel> Options { get; private set; } = [];

        [ObservableProperty]
        public partial IReadOnlyList<string> Selected { get; private set; } = [];

        [ObservableProperty]
        public partial string SearchText { get; set; } = string.Empty;

        public bool HasAvailableOptions => Options.Any(option => option.IsAvailable);

        public bool HasNoMatch => Options.All(option => !option.IsMatch);

        public void SetOptions(IEnumerable<AvailableGenre> genres)
        {
            Options = genres.Select(genre => new GenreOptionViewModel(genre)).ToArray();
            UpdateAvailability();
            UpdateMatches();
        }

        public void Select(IEnumerable<string> genres)
        {
            var selected = genres.Distinct().ToArray();
            if (!Selected.SequenceEqual(selected))
                Selected = selected;
        }

        [RelayCommand]
        void Add(string? genre)
        {
            var added = Options.FirstOrDefault(option => option.Genre == genre && option.IsAvailable);
            if (added != null)
                Selected = [.. Selected, added.Genre];
        }

        [RelayCommand]
        void Remove(string? genre) => Select(Selected.Where(selected => selected != genre));

        partial void OnSelectedChanged(IReadOnlyList<string> value) => UpdateAvailability();

        partial void OnSearchTextChanged(string value) => UpdateMatches();

        void UpdateAvailability()
        {
            foreach (var option in Options)
                option.IsAvailable = CanAdd(option);

            OnPropertyChanged(nameof(HasAvailableOptions));
        }

        void UpdateMatches()
        {
            var search = SearchText.Trim();
            foreach (var option in Options)
                option.IsMatch = option.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase);

            OnPropertyChanged(nameof(HasNoMatch));
        }

        bool CanAdd(GenreOptionViewModel option) =>
            !Selected.Contains(option.Genre)
            && Selected.All(option.IsCompatibleWith)
            && Options.All(other => !Selected.Contains(other.Genre) || other.IsCompatibleWith(option.Genre));
    }
}
