using System.Text.RegularExpressions;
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

        readonly WrapPanel _panel = new WrapPanel { Orientation = Orientation.Horizontal };

        readonly List<string> _selected = [];

        IReadOnlyList<AvailableGenre> _options = [];

        public event EventHandler? SelectionChanged;

        public IReadOnlyList<string> SelectedGenres => _selected.ToArray();

        public bool IconOnly { get; set; }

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
            _panel.Children.Clear();

            foreach (var genre in _selected)
            {
                var pill = new Button
                {
                    Content = IsInline ? CreateInlinePillContent(genre) : DisplayName(genre) + "  ×",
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
                pill.Classes.Add("genre-pill");
                pill.Bind(BackgroundProperty, this.GetResourceObservable(PillBackgroundResource));
                pill.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Text.Primary"));

                pill.Click += (_, _) =>
                {
                    _selected.Remove(genre);
                    Rebuild();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                };

                AutomationProperties.SetName(pill, "Remove " + DisplayName(genre));
                _panel.Children.Add(pill);
            }

            var menu = new MenuFlyout();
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

            foreach (var option in _options)
            {
                var item = new MenuItem { Header = DisplayName(option.Genre), IsEnabled = CanAdd(option) };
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

            object addContent = IconOnly ? new MusifyIcon { Kind = "Plus" } : "+ Add";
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
                IsEnabled = menu.Items.OfType<MenuItem>().Any(item => item.IsEnabled),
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
            _panel.Children.Add(add);
            return add;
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

        public static string DisplayName(string genre) => genre switch
        {
            "HipHop" => "Hip Hop",
            "RnB" => "R&B",
            "DrumAndBass" => "Drum and Bass",
            "KPop" => "K-Pop",
            "Lofi" => "Lo-fi",
            _ => Regex.Replace(genre, "([a-z0-9])([A-Z])", "$1 $2")
        };
    }
}
