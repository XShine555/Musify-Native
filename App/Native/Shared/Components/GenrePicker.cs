using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Native.Core.Models.Tracks;

namespace Native.Shared.Components
{
    /// <summary>Native genre pills backed by the server's available and incompatible genre pairs.</summary>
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

        /// <summary>Resource key for the selected-genre pill background; rows on a lighter surface pass a lighter brush.</summary>
        public string PillBackgroundResource { get; set; } = "Musify.Brush.Background.Raised";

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

        void Rebuild()
        {
            // The icon-only picker is a single table-cell control; the 42 px minimum is for editor forms with pills.
            MinHeight = IconOnly && _selected.Count == 0 ? 24 : 42;
            _panel.Children.Clear();

            foreach (var genre in _selected)
            {
                var pill = new Button
                {
                    Content = DisplayName(genre) + "  ×",
                    FontSize = 13,
                    MinHeight = 30,
                    Padding = new Thickness(10, 4),
                    CornerRadius = new CornerRadius(15),
                    BorderThickness = new Thickness(0),
                    Margin = new Thickness(0, 4, 8, 4)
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
            menu.Bind(
                MenuFlyout.FlyoutPresenterThemeProperty,
                this.GetResourceObservable("Musify.GenreMenuPresenterTheme"));
            menu.Bind(MenuFlyout.ItemContainerThemeProperty, this.GetResourceObservable("Musify.GenreMenuItemTheme"));

            foreach (var option in _options)
            {
                var item = new MenuItem { Header = DisplayName(option.Genre), IsEnabled = CanAdd(option) };
                item.Click += (_, _) =>
                {
                    _selected.Add(option.Genre);
                    Rebuild();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                };
                menu.Items.Add(item);
            }

            object addContent = IconOnly ? new MusifyIcon { Kind = "Plus", Size = 16 } : "+ Add";
            var plusIcon = addContent as MusifyIcon;
            if (plusIcon != null)
                plusIcon.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Icon.Secondary"));

            var add = new Button
            {
                Content = addContent,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                FontSize = 13,
                MinHeight = IconOnly ? 24 : 38,
                MinWidth = IconOnly ? 24 : 0,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                IsEnabled = menu.Items.OfType<MenuItem>().Any(item => item.IsEnabled),
                Flyout = menu
            };
            add.Classes.Add("text-action");
            add.Bind(ForegroundProperty, this.GetResourceObservable("Musify.Brush.Text.Secondary"));
            AutomationProperties.SetName(add, "Add genre");
            _panel.Children.Add(add);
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
