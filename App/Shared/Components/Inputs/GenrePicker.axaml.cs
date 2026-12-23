using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Inputs
{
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

        IDisposable? _sizeSubscription;

        bool _isSheetMode;

        public GenrePicker()
        {
            InitializeComponent();
            _menuFlyout = (MenuFlyout)AddButton.Flyout!;
            MenuExitMotion.Attach(GenreMenu);
            AddButton.Click += OnAddClicked;
            Sheet.OptionChosen += OnSheetOptionChosen;
            Sheet.SearchTextChanged += (_, _) => ShowSheetOptions();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            if (TopLevel.GetTopLevel(this) is not { } topLevel)
                return;

            _sizeSubscription?.Dispose();
            _sizeSubscription = topLevel.GetObservable(BoundsProperty).Subscribe(new BoundsObserver(UpdateMode));
            UpdateMode();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _sizeSubscription?.Dispose();
            _sizeSubscription = null;
            Sheet.Close();
        }

        // On a phone the genres open as a bottom sheet, so the desktop menu is detached from the button.
        void UpdateMode()
        {
            var phone = OptionSheet.IsPhoneWidth(this);
            if (phone == _isSheetMode && (phone ? AddButton.Flyout == null : AddButton.Flyout != null))
                return;

            _isSheetMode = phone;
            if (phone)
            {
                GenreMenu.Hide();
                AddButton.Flyout = null;
            }
            else
            {
                Sheet.Close();
                AddButton.Flyout = _menuFlyout;
            }
        }

        void OnAddClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (!_isSheetMode || Sheet.IsOpen)
                return;

            Sheet.Title = UiText.AddGenres;
            Sheet.ShowsSearch = true;
            Sheet.SearchPlaceholder = UiText.SearchGenres;
            Sheet.ShowsDone = false;
            Sheet.SearchText = string.Empty;
            ShowSheetOptions();
            Sheet.Open();
        }

        void ShowSheetOptions()
        {
            var search = Sheet.SearchText.Trim();
            Sheet.SetOptions(_options
                .Where(option => DisplayName(option.Genre).Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(option => new DropdownOption(option.Genre, DisplayName(option.Genre), CanAdd(option.Genre), IsSelected: false)));
        }

        void OnSheetOptionChosen(object? sender, DropdownOption option)
        {
            if (option.Value != null)
                AddGenre(option.Value);

            Sheet.Close();
        }

        sealed class BoundsObserver(Action changed) : IObserver<Rect>
        {
            public void OnCompleted()
            {
            }

            public void OnError(Exception error)
            {
            }

            public void OnNext(Rect value) => changed();
        }

        public event EventHandler? SelectionChanged;

        readonly MenuFlyout _menuFlyout;

        MenuFlyout GenreMenu => _menuFlyout;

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
