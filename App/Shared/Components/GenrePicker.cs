using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components
{
    public sealed class GenrePicker : UserControl
    {
        public static readonly FuncValueConverter<string, string> DisplayNameConverter =
            new FuncValueConverter<string, string>(genre => DisplayName(genre ?? string.Empty));

        public static readonly FuncValueConverter<IEnumerable<string>, string> DisplayNameListConverter =
            new FuncValueConverter<IEnumerable<string>, string>(genres =>
                string.Join(", ", (genres ?? []).Select(DisplayName)));

        readonly WrapPanel _panel = new WrapPanel { Orientation = Orientation.Horizontal };

        readonly List<string> _selected = [];

        IReadOnlyList<AvailableGenre> _options = [];

        public event EventHandler? SelectionChanged;

        public IReadOnlyList<string> SelectedGenres => _selected.ToArray();

        public bool IconOnly { get; set; }

        public bool IsEditField { get; set; }

        public bool IsInline { get; set; }

        public WrapPanelItemsAlignment ItemsAlignment
        {
            get => _panel.ItemsAlignment;
            set => _panel.ItemsAlignment = value;
        }

        public string PillBackgroundResource { get; set; } = "Musify.Brush.Background.OnRaised";

        public GenrePicker()
        {
            Content = _panel;
            MinHeight = 42;
        }

        public void SetOptions(IEnumerable<AvailableGenre> options)
        {
            _options = options.ToArray();
            Rebuild();
        }

        public void SetSelected(IEnumerable<string> genres)
        {
            _selected.Clear();
            _selected.AddRange(genres.Distinct());
            Rebuild();
        }

        Button Rebuild()
        {
            MinHeight = IsInline ? 0 : IconOnly && _selected.Count == 0 ? 24 : 42;
            _panel.ItemSpacing = _panel.LineSpacing = IsInline ? 8 : 0;
            if (IsEditField)
            {
                MinHeight = 30;
                _panel.ItemSpacing = _panel.LineSpacing = 8;
            }

            _panel.Children.Clear();

            foreach (var genre in _selected)
            {
                var pill = new Button
                {
                    Content = IsInline
                        ? CreateInlinePillContent(genre)
                        : IsEditField ? CreateFieldPillContent(genre) : DisplayName(genre) + "  ×",
                    FontSize = 13,
                    MinHeight = 30,
                    Padding = new Thickness(10, 4),
                    CornerRadius = new CornerRadius(15),
                    BorderThickness = new Thickness(0),
                    Margin = IsInline ? default : new Thickness(0, 4, 8, 4),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (IsEditField)
                {
                    pill.Margin = default;
                    pill.Height = 30;
                    pill.Padding = new Thickness(12, 0, 4, 0);
                }

                pill.Classes.Add("genre-pill");
                pill.Bind(BackgroundProperty, this.GetResourceObservable(PillBackgroundResource));
                pill.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Text.Primary"));

                pill.Click += (_, _) =>
                {
                    _selected.Remove(genre);
                    Rebuild();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                };

                AutomationProperties.SetName(pill, UiTextFormatter.Format(UiText.RemoveTagFormat, DisplayName(genre)));
                _panel.Children.Add(pill);
            }

            var menu = new MenuFlyout();
            if (IsEditField)
            {
                menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
                menu.VerticalOffset = 8;
                menu.FlyoutPresenterClasses.Add("edit-genre-menu");
            }

            if (IsInline)
            {
                menu.Placement = PlacementMode.BottomEdgeAlignedRight;
                menu.OverlayDismissEventPassThrough = true;
                menu.Bind(MenuFlyout.VerticalOffsetProperty, this.GetResourceObservable("Musify.Spacing.ExtraSmall"));
                menu.FlyoutPresenterClasses.Add("music-genre-menu");
            }

            menu.Bind(
                MenuFlyout.FlyoutPresenterThemeProperty,
                this.GetResourceObservable("Musify.GenreMenuPresenterTheme"));
            menu.Bind(MenuFlyout.ItemContainerThemeProperty, this.GetResourceObservable("Musify.GenreMenuItemTheme"));

            var search = CreateSearchItem();
            menu.Items.Add(search.Item);

            foreach (var option in _options)
            {
                var item = new MenuItem { Header = DisplayName(option.Genre), IsEnabled = CanAdd(option), Tag = option.Genre };
                item.Classes.Set("music-genre-option", IsInline);
                item.Click += (_, _) =>
                {
                    _selected.Add(option.Genre);
                    var trigger = Rebuild();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);

                    if (IsInline)
                        Dispatcher.UIThread.Post(() => trigger.Focus(), DispatcherPriority.Input);
                };
                menu.Items.Add(item);
            }

            var noMatch = new MenuItem { Header = UiText.NoGenresMatchThisSearch, IsEnabled = false, IsVisible = false };
            noMatch.Classes.Set("music-genre-option", IsInline);
            menu.Items.Add(noMatch);
            search.Input.TextChanged += (_, _) => FilterMenu(menu, search.Input.Text, noMatch);
            menu.Opened += (_, _) =>
                Dispatcher.UIThread.Post(() => search.Input.Focus(NavigationMethod.Tab), DispatcherPriority.Input);
            menu.Closed += (_, _) => search.Input.Text = string.Empty;

            object addContent = IsEditField ? UiText.AddGenres : IconOnly ? new MusifyIcon { Kind = "Plus" } : UiText.PlusAdd;
            if (addContent is MusifyIcon plusIcon)
            {
                plusIcon.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Icon.Secondary"));
                plusIcon.Size = 16;
            }

            MenuExitMotion.Attach(menu);

            var add = new Button
            {
                Content = addContent,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                FontSize = 13,
                MinHeight = IconOnly ? 24 : IsInline ? 0 : 38,
                MinWidth = IconOnly ? 24 : 0,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = menu.Items.OfType<MenuItem>().Any(item => item.Tag is string && item.IsEnabled),
                Flyout = menu
            };
            add.Classes.Add("text-action");
            if (IsInline)
            {
                add.Classes.Add("music-genre-trigger");
                add.KeyDown += (_, eventArgs) =>
                {
                    if (!menu.IsOpen && (eventArgs.Key == Key.Down || eventArgs.Key == Key.Up))
                    {
                        menu.ShowAt(add);
                        eventArgs.Handled = true;
                    }
                };
            }

            add.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Text.Secondary"));
            AutomationProperties.SetName(add, UiText.AddGenre);
            // The edit field names its trigger and keeps it on the pill row.
            if (IsEditField)
            {
                add.MinHeight = 30;
                add.Padding = new Thickness(4, 0);
                add.FontWeight = FontWeight.Medium;
                add.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Text.Primary"));
            }

            _panel.Children.Add(add);
            return add;
        }

        // The WebApp genre menu starts with a search field the height of an option.
        static (MenuItem Item, TextBox Input) CreateSearchItem()
        {
            var input = new TextBox
            {
                PlaceholderText = UiText.SearchGenres,
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            input.Classes.Add("search-field");
            input.Classes.Add("searchable-dropdown-input");
            AutomationProperties.SetName(input, UiText.SearchGenres);
            Grid.SetColumn(input, 1);

            var icon = new MusifyIcon { Kind = "Search", Size = 16 };
            icon.Bind(ForegroundProperty, icon.GetResourceObservable("Musify.Brush.Icon.Secondary"));

            var box = new Border
            {
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("16,*"),
                    ColumnSpacing = 8,
                    Children = { icon, input }
                }
            };
            box.Classes.Add("searchable-dropdown-search");

            var item = new MenuItem { Header = box, StaysOpenOnClick = true };
            item.Classes.Add("genre-menu-search");
            return (item, input);
        }

        static void FilterMenu(MenuFlyout menu, string? text, MenuItem noMatch)
        {
            var search = (text ?? string.Empty).Trim();
            var hasMatch = false;
            foreach (var item in menu.Items.OfType<MenuItem>())
            {
                if (item.Tag is not string genre)
                    continue;

                item.IsVisible = DisplayName(genre).Contains(search, StringComparison.OrdinalIgnoreCase);
                hasMatch |= item.IsVisible;
            }

            noMatch.IsVisible = !hasMatch;
        }

        static StackPanel CreateFieldPillContent(string genre)
        {
            var remove = new Border
            {
                Width = 22,
                Height = 22,
                Child = new MusifyIcon { Kind = "ClosePlain", Size = 14 }
            };

            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = DisplayName(genre), VerticalAlignment = VerticalAlignment.Center },
                    remove
                }
            };
        }

        static Grid CreateInlinePillContent(string genre)
        {
            var label = new TextBlock
            {
                Text = DisplayName(genre),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            var remove = new TextBlock { Text = "×", VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(remove, 1);

            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 4,
                Children = { label, remove }
            };
        }

        bool CanAdd(AvailableGenre option) =>
            !_selected.Contains(option.Genre)
            && !option.IncompatibleWith.Any(_selected.Contains)
            && !_options.Any(other => _selected.Contains(other.Genre) && other.IncompatibleWith.Contains(option.Genre));

        public static string DisplayName(string genre) => GenreNames.DisplayName(genre);
    }
}
