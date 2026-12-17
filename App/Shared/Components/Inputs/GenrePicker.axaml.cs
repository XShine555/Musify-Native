using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Inputs
{
    // The genre field of the song editors: the selected genres as removable pills, followed by a button that opens a
    // searchable menu of the genres that can still be added.
    public sealed partial class GenrePicker : UserControl
    {
        public static readonly FuncValueConverter<string, string> DisplayNameConverter =
            new FuncValueConverter<string, string>(genre => DisplayName(genre ?? string.Empty));

        public static readonly FuncValueConverter<IEnumerable<string>, string> DisplayNameListConverter =
            new FuncValueConverter<IEnumerable<string>, string>(genres =>
                string.Join(", ", (genres ?? []).Select(DisplayName)));

        public static readonly FuncValueConverter<string, string> RemoveLabelConverter =
            new FuncValueConverter<string, string>(genre =>
                UiTextFormatter.Format(UiText.RemoveTagFormat, DisplayName(genre ?? string.Empty)));

        readonly List<string> _selected = [];

        readonly List<MenuItem> _optionItems = [];

        IReadOnlyList<AvailableGenre> _options = [];

        public GenrePicker()
        {
            InitializeComponent();
            MenuExitMotion.Attach(GenreMenu);
        }

        public event EventHandler? SelectionChanged;

        MenuFlyout GenreMenu => (MenuFlyout)AddButton.Flyout!;

        public IReadOnlyList<string> SelectedGenres => _selected.ToArray();

        public static string DisplayName(string genre) => GenreNames.DisplayName(genre);

        public void SetOptions(IEnumerable<AvailableGenre> options)
        {
            _options = options.ToArray();

            foreach (var item in _optionItems)
                GenreMenu.Items.Remove(item);

            _optionItems.Clear();
            var index = GenreMenu.Items.IndexOf(NoMatchItem);
            foreach (var option in _options)
            {
                var item = new MenuItem { Header = DisplayName(option.Genre), Tag = option.Genre };
                item.Click += (_, _) => AddGenre(option.Genre);
                _optionItems.Add(item);
                GenreMenu.Items.Insert(index++, item);
            }

            UpdateAvailability();
        }

        public void SetSelected(IEnumerable<string> genres)
        {
            _selected.Clear();
            _selected.AddRange(genres.Distinct());
            ShowSelection();
        }

        void AddGenre(string genre)
        {
            _selected.Add(genre);
            ShowSelection();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        void OnRemoveClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Control { DataContext: string genre })
                return;

            _selected.Remove(genre);
            ShowSelection();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        // Rebuilds the pills in front of the add button, which always ends the row.
        void ShowSelection()
        {
            while (Pills.Children.Count > 1)
                Pills.Children.RemoveAt(0);

            var template = (IDataTemplate)Resources["PillTemplate"]!;
            for (var index = 0; index < _selected.Count; index++)
            {
                var pill = template.Build(_selected[index])!;
                pill.DataContext = _selected[index];
                Pills.Children.Insert(index, pill);
            }

            UpdateAvailability();
        }

        void UpdateAvailability()
        {
            foreach (var item in _optionItems)
                item.IsEnabled = CanAdd((string)item.Tag!);

            AddButton.IsEnabled = _optionItems.Any(item => item.IsEnabled);
        }

        bool CanAdd(string genre)
        {
            var option = _options.First(candidate => candidate.Genre == genre);
            return !_selected.Contains(genre)
                && !option.IncompatibleWith.Any(_selected.Contains)
                && !_options.Any(other => _selected.Contains(other.Genre) && other.IncompatibleWith.Contains(genre));
        }

        void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs)
        {
            var search = (SearchInput.Text ?? string.Empty).Trim();
            var hasMatch = false;
            foreach (var item in _optionItems)
            {
                item.IsVisible = ((string)item.Header!).Contains(search, StringComparison.OrdinalIgnoreCase);
                hasMatch |= item.IsVisible;
            }

            NoMatchItem.IsVisible = !hasMatch;
        }

        void OnMenuOpened(object? sender, EventArgs eventArgs)
        {
            Dispatcher.UIThread.Post(() => SearchInput.Focus(NavigationMethod.Tab), DispatcherPriority.Input);
        }

        void OnMenuClosed(object? sender, EventArgs eventArgs)
        {
            SearchInput.Text = string.Empty;
        }
    }
}
