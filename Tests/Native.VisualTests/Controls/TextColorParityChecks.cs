using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;
using Native.Features.Explore;
using Native.Features.Music;

namespace Native.VisualTests.Controls
{
    internal static class TextColorParityChecks
    {
        private sealed record ColorSample(
            string Element,
            string? Text,
            string? Foreground,
            string? ContentPresenterForeground,
            string? Background,
            double? EffectiveOpacity,
            bool? IsEnabled);

        public static void Run(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 900, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);
            Check(TextOptions.GetTextRenderingMode(window) == TextRenderingMode.Antialias,
                "Application windows use grayscale text antialiasing like WebApp");

            var samples = new List<ColorSample>();
            var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
            var placeholder = search.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(block => block.IsEffectivelyVisible
                    && EffectiveOpacity(block) > 0
                    && block.Text == "What do you want to listen to?");
            samples.Add(new ColorSample(
                "TopBar search placeholder",
                placeholder.Text,
                ColorOf(placeholder.Foreground),
                null,
                EffectiveOpacity: EffectiveOpacity(placeholder),
                Background: null,
                IsEnabled: null));
            foreach (var ancestor in placeholder.GetVisualAncestors()
                         .OfType<Control>()
                         .Prepend(placeholder)
                         .Where(control => control.Opacity != 1))
                Console.WriteLine($"Placeholder opacity: {ancestor.GetType().Name} #{ancestor.Name} = {ancestor.Opacity}");

            PageInteractionChecks.Navigate(window, view, 1360, "Explore");
            var navigation = view.FindControl<Control>("DesktopNavigation")!;
            CaptureTextBlocks("Navigation", navigation, samples);
            var explore = (ExplorePage)view.FindControl<ContentControl>("PageHost")!.Content!;
            CaptureTextBlocks("Explore", explore, samples);
            CaptureButtons("Explore", explore, samples, predicate: null);

            PageInteractionChecks.Navigate(window, view, 1360, "Music");
            var music = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            Wait(window, () => fixture.ViewModel.Library.MyTracks.Count > 0 &&
                               music.FindControl<ComboBox>("GenreFilter")!.Items.Count > 0);
            CaptureTextBlocks("Music", music, samples);
            CaptureButtons("Music", music, samples, predicate: null);
            CaptureComboBoxes("Music", music, samples);
            var genreFilter = music.FindControl<ComboBox>("GenreFilter")!;
            CaptureSelectedComboItem(window, genreFilter, "All genres", samples);
            var statusFilter = music.FindControl<ComboBox>("StatusFilter")!;
            CaptureSelectedComboItem(window, statusFilter, "All statuses", samples);

            genreFilter.IsEnabled = false;
            VisualHarness.Pump(window);
            CaptureComboTrigger("Music disabled GenreFilter", genreFilter, samples);
            genreFilter.IsEnabled = true;
            VisualHarness.Pump(window);
            VisualHarness.Capture(window, directory, "text-color-parity-music-1360");
            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();

            var genrePicker = new GenrePicker();
            genrePicker.SetOptions([
                new Native.Core.Models.Tracks.AvailableGenre("Pop", Array.Empty<string>()),
                new Native.Core.Models.Tracks.AvailableGenre("Rock", Array.Empty<string>())
            ]);
            genrePicker.SetSelected(["Pop"]);
            var primaryButton = new Button { Content = "Upload songs", Classes = { "primary-action" } };
            var secondaryButton = new Button { Content = "Add genre", Classes = { "text-action" } };
            var genericRoot = new StackPanel
            {
                Spacing = 12,
                Children = { genrePicker, primaryButton, secondaryButton }
            };
            var genericWindow = new Window { Width = 520, Height = 300, Content = genericRoot };
            genericWindow.Show();
            VisualHarness.Pump(genericWindow);
            CaptureTextBlocks("GenrePicker", genrePicker, samples);
            CaptureButtons("GenrePicker", genrePicker, samples, predicate: null);

            var addGenre = genrePicker.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Add genre");
            PageInteractionChecks.Click(genericWindow, addGenre);
            var genreMenu = (MenuFlyout)addGenre.Flyout!;
            var rock = genreMenu.Items.OfType<MenuItem>().Single(item => item.Header as string == "Rock");
            Wait(genericWindow, () => rock.Bounds.Height > 0);
            foreach (var item in genreMenu.Items.OfType<MenuItem>())
            {
                var header = item.GetVisualDescendants().OfType<ContentPresenter>().First();
                samples.Add(new ColorSample("GenrePicker menu option", item.Header as string, null,
                    ColorOf(header.Foreground), EffectiveOpacity: EffectiveOpacity(header), IsEnabled: item.IsEnabled,
                    Background: null));
            }

            var genreRoot = TopLevel.GetTopLevel(rock)!;
            var rockPoint = rock.TranslatePoint(new Point(rock.Bounds.Width / 2, rock.Bounds.Height / 2), genreRoot)!.Value;
            genreRoot.MouseMove(rockPoint, RawInputModifiers.None);
            genreRoot.MouseDown(rockPoint, MouseButton.Left);
            genreRoot.MouseUp(rockPoint, MouseButton.Left);
            VisualHarness.Pump(genericWindow);
            Check(genrePicker.SelectedGenres.SequenceEqual(new[] { "Pop", "Rock" }),
                "Pointer selection in the genre popup updates the selected pills");

            var removeRock = genrePicker.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Remove Rock");
            PageInteractionChecks.Click(genericWindow, removeRock);
            Check(genrePicker.SelectedGenres.SequenceEqual(new[] { "Pop" }),
                "Pointer removal of a selected genre updates the editor state");
            CaptureButtons("Generic", genericRoot, samples,
                button => button == primaryButton || button == secondaryButton);
            genericWindow.Close();

            Directory.CreateDirectory(directory);
            var outputPath = Path.Combine(directory, "text-color-parity.json");
            File.WriteAllText(outputPath, JsonSerializer.Serialize(new
            {
                Theme = Application.Current?.ActualThemeVariant.ToString(),
                ExpectedDark = new { Primary = "#DEDFD9", Secondary = "#B8BDC1", OnAccent = "#050506", Accent = "#419C7C" },
                Samples = samples
            }, new JsonSerializerOptions { WriteIndented = true }));

            Check(Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark,
                "Text color audit must run with the Dark theme active");
            CheckSample(samples, "Explore", "Pop", "#B8BDC1", requirePresenter: true);
            CheckSample(
                samples,
                "TopBar search placeholder",
                "What do you want to listen to?",
                "#B8BDC1",
                requirePresenter: false);
            Check(samples.Single(sample => sample.Element == "TopBar search placeholder").EffectiveOpacity == 1,
                "Topbar search placeholder uses the web's full secondary text opacity");
            CheckSample(samples, "Navigation", "Home", "#B8BDC1", requirePresenter: false);
            CheckSample(samples, "Navigation", "Explore", "#B8BDC1", requirePresenter: false);
            CheckSample(samples, "Music", "Midnight City", "#DEDFD9", requirePresenter: false);
            CheckSample(samples, "Music", "M83", "#B8BDC1", requirePresenter: false);
            CheckSample(samples, "Music ComboBox GenreFilter", "All genres", "#B8BDC1", requirePresenter: true);
            CheckSelectedComboItem(samples, "GenreFilter", "All genres", "#DEDFD9", "#18181B", "unhovered");
            CheckSelectedComboItem(samples, "GenreFilter", "All genres", "#DEDFD9", "#18181B", "hovered");
            CheckSelectedComboItem(samples, "StatusFilter", "All statuses", "#DEDFD9", "#18181B", "unhovered");
            CheckSelectedComboItem(samples, "StatusFilter", "All statuses", "#DEDFD9", "#18181B", "hovered");
            CheckDisabledComboOpacity(samples, "Music disabled GenreFilter", 0.4);
            Check(samples
                    .Where(sample => sample.Element.StartsWith("ComboBoxItem ") && sample.Element.EndsWith(" unselected"))
                    .All(sample => sample.ContentPresenterForeground == "#DEDFD9"),
                "Unselected dropdown options use primary text like WebApp Dropdown.option");
            CheckSample(samples, "Generic", "Upload songs", "#050506", requirePresenter: true);
            CheckSample(samples, "Generic", "Add genre", "#419C7C", requirePresenter: true);
            CheckSample(samples, "GenrePicker", "Pop  ×", "#DEDFD9", requirePresenter: true);
            CheckSample(samples, "GenrePicker menu option", "Rock", "#DEDFD9", requirePresenter: true);
            CheckSample(samples, "GenrePicker menu option", "Pop", "#DEDFD9", requirePresenter: true);
            Check(
                Math.Abs(samples.Single(sample => sample.Element == "GenrePicker menu option" && sample.Text == "Pop")
                    .EffectiveOpacity!.Value - 0.4) < 0.01,
                "Selected genre stays visible and disabled at the Web dropdown opacity");

            Console.WriteLine($"PASS: rendered text and button presenter colors recorded in {outputPath}");
        }

        private static void CaptureTextBlocks(string scope, Control root, ICollection<ColorSample> samples)
        {
            foreach (var block in root.GetVisualDescendants().OfType<TextBlock>())
            {
                if (string.IsNullOrWhiteSpace(block.Text))
                    continue;
                samples.Add(new ColorSample(
                    $"{scope} TextBlock",
                    block.Text,
                    ColorOf(block.Foreground),
                    null,
                    Background: null,
                    EffectiveOpacity: null,
                    IsEnabled: null));
            }
        }

        private static void CaptureButtons(string scope, Control root, ICollection<ColorSample> samples,
            Func<Button, bool>? predicate)
        {
            foreach (var button in root.GetVisualDescendants()
                         .OfType<Button>()
                         .Where(button => predicate?.Invoke(button) ?? true))
            {
                var content = button.Content switch
                {
                    string text => text,
                    TextBlock block => block.Text,
                    _ => AutomationProperties.GetName(button)
                };
                foreach (var presenter in button.GetVisualDescendants().OfType<ContentPresenter>())
                {
                    samples.Add(new ColorSample($"{scope} Button {string.Join(" ", button.Classes)} {content}", content,
                        ColorOf(button.Foreground), ColorOf(presenter.Foreground), Background: null, EffectiveOpacity: null,
                        IsEnabled: null));
                }
            }
        }

        private static void CaptureComboBoxes(string scope, Control root, ICollection<ColorSample> samples)
        {
            foreach (var comboBox in root.GetVisualDescendants().OfType<ComboBox>())
            {
                var text = (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? comboBox.PlaceholderText;
                var presenters = comboBox.GetVisualDescendants().OfType<ContentPresenter>().ToArray();
                if (presenters.Length == 0)
                    samples.Add(new ColorSample(
                        $"{scope} ComboBox {comboBox.Name}",
                        text,
                        ColorOf(comboBox.Foreground),
                        null,
                        IsEnabled: comboBox.IsEnabled,
                        Background: null,
                        EffectiveOpacity: null));
                else
                    foreach (var presenter in presenters)
                        samples.Add(new ColorSample($"{scope} ComboBox {comboBox.Name}", text,
                            ColorOf(comboBox.Foreground), ColorOf(presenter.Foreground),
                            Background: ColorOf(presenter.Background), EffectiveOpacity: EffectiveOpacity(presenter),
                            IsEnabled: comboBox.IsEnabled));
            }
        }

        private static void CaptureComboTrigger(string scope, ComboBox comboBox, ICollection<ColorSample> samples)
        {
            var presenter = comboBox.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();
            samples.Add(new ColorSample($"{scope} {comboBox.Name}",
                (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? comboBox.PlaceholderText,
                ColorOf(comboBox.Foreground), presenter == null ? null : ColorOf(presenter.Foreground),
                presenter == null ? null : ColorOf(presenter.Background),
                presenter == null ? EffectiveOpacity(comboBox) : EffectiveOpacity(presenter), comboBox.IsEnabled));
        }

        private static ComboBoxItem CaptureSelectedComboItem(Window window, ComboBox comboBox, string itemText,
            ICollection<ColorSample> samples)
        {
            PageInteractionChecks.Click(window, comboBox);
            Wait(window, () => comboBox.IsDropDownOpen);
            var selected = FindPopupItems(comboBox).FirstOrDefault(item =>
                string.Equals(item.Content?.ToString(), itemText, StringComparison.OrdinalIgnoreCase));
            Check(selected != null, $"Open {comboBox.Name} popup contains selected item '{itemText}'");
            var item = selected!;
            foreach (var option in FindPopupItems(comboBox).Where(option => !option.IsSelected))
            {
                var optionPresenter = option.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();
                if (optionPresenter != null)
                    CaptureComboItem(comboBox, option, optionPresenter, "unselected", samples);
            }

            var presenter = item.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();
            Check(presenter != null, $"{comboBox.Name} item '{itemText}' has a content presenter");
            CaptureComboItem(comboBox, item, presenter!, "unhovered", samples);

            var itemCenter = new Point(item.Bounds.Width / 2, item.Bounds.Height / 2);
            var popupRoot = TopLevel.GetTopLevel(item)!;
            popupRoot.MouseMove(item.TranslatePoint(itemCenter, popupRoot)!.Value, RawInputModifiers.None);
            VisualHarness.Pump(window);
            Check(item.IsPointerOver, $"Pointer actually enters the {comboBox.Name} popup item");
            CaptureComboItem(comboBox, item, presenter!, "hovered", samples);

            PageInteractionChecks.Click(window, comboBox);
            Wait(window, () => !comboBox.IsDropDownOpen);
            return item;
        }

        private static IEnumerable<ComboBoxItem> FindPopupItems(ComboBox comboBox)
        {
            var direct = comboBox.GetVisualDescendants().OfType<ComboBoxItem>().ToArray();
            if (direct.Length > 0)
                return direct;

            var popup = comboBox.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
            return popup?.Child is Control child
                ? child.GetVisualDescendants().OfType<ComboBoxItem>()
                : [];
        }

        private static void CaptureComboItem(ComboBox comboBox, ComboBoxItem item, ContentPresenter presenter,
            string state, ICollection<ColorSample> samples)
        {
            samples.Add(new ColorSample($"ComboBoxItem {comboBox.Name} {state}", item.Content?.ToString(),
                ColorOf(item.Foreground), ColorOf(presenter.Foreground), ColorOf(presenter.Background),
                EffectiveOpacity(presenter), item.IsEnabled));
        }

        private static double EffectiveOpacity(Control control) =>
            control.GetVisualAncestors()
                .OfType<Control>()
                .Append(control)
                .Aggregate(1d, (value, ancestor) => value * ancestor.Opacity);

        private static void CheckSample(
            IReadOnlyCollection<ColorSample> samples,
            string scope,
            string text,
            string expected,
            bool requirePresenter)
        {
            var sample = samples.FirstOrDefault(item =>
                item.Element.StartsWith(scope, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Text, text, StringComparison.OrdinalIgnoreCase) &&
                (!requirePresenter || item.ContentPresenterForeground != null));
            Check(sample != null, $"Rendered color sample exists for {scope} text '{text}'");
            var actual = requirePresenter ? sample!.ContentPresenterForeground : sample!.Foreground;
            Check(string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
                $"{scope} text '{text}' foreground is {actual ?? "unset"}; expected {expected}");
        }

        private static void CheckSelectedComboItem(IReadOnlyCollection<ColorSample> samples, string comboName,
            string text, string expectedForeground, string expectedBackground, string state)
        {
            var sample = samples.FirstOrDefault(item =>
                item.Element == $"ComboBoxItem {comboName} {state}" && item.Text == text);
            Check(sample != null, $"Rendered {comboName} item '{text}' sample exists for {state}");
            Check(string.Equals(sample!.ContentPresenterForeground, expectedForeground, StringComparison.OrdinalIgnoreCase),
                $"{comboName} item '{text}' {state} foreground is {sample.ContentPresenterForeground ?? "unset"}; expected {expectedForeground}");
            Check(string.Equals(sample.Background, expectedBackground, StringComparison.OrdinalIgnoreCase),
                $"{comboName} item '{text}' {state} background is {sample.Background ?? "unset"}; expected {expectedBackground}");
        }

        private static void CheckDisabledComboOpacity(
            IReadOnlyCollection<ColorSample> samples,
            string scope,
            double expected)
        {
            var sample = samples.FirstOrDefault(item => item.Element.StartsWith(scope, StringComparison.OrdinalIgnoreCase));
            Check(sample != null && sample.IsEnabled == false, $"Disabled ComboBox sample exists for {scope}");
            Check(Math.Abs(sample!.EffectiveOpacity.GetValueOrDefault(1) - expected) < 0.01,
                $"{scope} effective opacity is {sample.EffectiveOpacity}; expected {expected:0.0}");
        }

        private static string? ColorOf(IBrush? brush) => brush switch
        {
            SolidColorBrush solid => FormatColor(solid.Color),
            null => null,
            _ => brush.ToString()
        };

        private static string FormatColor(Color color) => color.A == byte.MaxValue
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
            : color.ToString();

        private static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (ready())
                    return;
                Thread.Sleep(5);
            }
            while (Environment.TickCount64 - started < 5000);

            throw new InvalidOperationException("Text color audit did not reach a loaded page state.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
