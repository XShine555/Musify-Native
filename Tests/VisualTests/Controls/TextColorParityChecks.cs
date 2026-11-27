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
using Musify.Native;
using Musify.Native.Pages.Explore;
using Musify.Native.Pages.Music;
using Musify.Native.Shared.Components;

namespace Musify.Native.VisualTests.Controls
{
    static class TextColorParityChecks
    {
        sealed record ColorSample(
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
                    && block.Text == "What do you want to listen to…");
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
                               fixture.ViewModel.Music.GenreFilter.Options.Count > 1);
            CaptureTextBlocks("Music", music, samples);
            CaptureButtons("Music", music, samples, predicate: null);
            CaptureComboBoxes("Music", music, samples);
            var genreFilter = music.FindControl<SearchableDropdown>("GenreFilter")!;
            CheckGenreFilterDropdown(window, genreFilter);
            var statusFilter = music.FindControl<ComboBox>("StatusFilter")!;
            CaptureSelectedComboItem(window, statusFilter, "All statuses", samples);
            var statusIndex = statusFilter.SelectedIndex;
            statusFilter.Focus();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Wait(window, () => statusFilter.IsDropDownOpen);
            Check(statusFilter.SelectedIndex == statusIndex, "Arrow Down opens the filter before changing its value");
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Wait(window, () => !statusFilter.IsDropDownOpen);

            genreFilter.IsEnabled = false;
            VisualHarness.Pump(window);
            var disabledTrigger = genreFilter.FindControl<Button>("Trigger")!;
            Check(Math.Abs(disabledTrigger.Opacity - 0.4) < 0.01, "A disabled genre filter fades like the web dropdown");
            genreFilter.IsEnabled = true;
            VisualHarness.Pump(window);
            VisualHarness.Capture(window, directory, "text-color-parity-music-1360");

            statusFilter.Focus();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Wait(window, () => statusFilter.IsDropDownOpen);
            window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Wait(window, () => !statusFilter.IsDropDownOpen && !fixture.ViewModel.Music.IsLoading
                                && fixture.ViewModel.Music.DisplayedTracks.Count == 1);
            Check(fixture.ViewModel.Music.DisplayedTracks[0].Title == "Something for You",
                "Choosing Errors with the keyboard applies the status filter");
            window.Close();
            view.DisposeAsync().CompleteSynchronously();

            var genrePicker = new GenrePicker();
            genrePicker.SetOptions([
                new Musify.Native.Core.Models.Tracks.AvailableGenre("Pop", Array.Empty<string>()),
                new Musify.Native.Core.Models.Tracks.AvailableGenre("Rock", Array.Empty<string>())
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
            SettleMotion();
            var rockHeader = rock.GetVisualDescendants().OfType<ContentPresenter>().First();
            Wait(genericWindow, () => EffectiveOpacity(rockHeader) >= 0.999);
            // The search row and the hidden no-match message are not genre choices.
            foreach (var item in genreMenu.Items.OfType<MenuItem>().Where(item => item.Tag is string))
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
            CheckInlineGenreDropdown();

            Directory.CreateDirectory(directory);
            var outputPath = Path.Combine(directory, "text-color-parity.json");
            File.WriteAllText(outputPath, JsonSerializer.Serialize(new
            {
                Theme = Application.Current?.ActualThemeVariant.ToString(),
                ExpectedDark = new { Primary = "#DEDFD9", Secondary = "#B8BDC1", OnAccent = "#050506", Accent = "#6982C9" },
                Samples = samples
            }, new JsonSerializerOptions { WriteIndented = true }));

            Check(Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark,
                "Text color audit must run with the Dark theme active");
            CheckSample(samples, "Explore", "Pop", "#B8BDC1", requirePresenter: true);
            CheckSample(
                samples,
                "TopBar search placeholder",
                "What do you want to listen to…",
                "#B8BDC1",
                requirePresenter: false);
            Check(samples.Single(sample => sample.Element == "TopBar search placeholder").EffectiveOpacity == 1,
                "Topbar search placeholder uses the web's full secondary text opacity");
            CheckSample(samples, "Navigation", "Home", "#B8BDC1", requirePresenter: false);
            CheckSample(samples, "Navigation", "Explore", "#6982C9", requirePresenter: false);
            CheckSample(samples, "Music", "Midnight City", "#DEDFD9", requirePresenter: false);
            CheckSample(samples, "Music", "M83", "#B8BDC1", requirePresenter: false);
            CheckSelectedComboItem(samples, "StatusFilter", "All statuses", "#DEDFD9", "#18181B", "unhovered");
            CheckSelectedComboItem(samples, "StatusFilter", "All statuses", "#DEDFD9", "#18181B", "hovered");
            Check(samples
                    .Where(sample => sample.Element.StartsWith("ComboBoxItem ", StringComparison.Ordinal) && sample.Element.EndsWith(" unselected", StringComparison.Ordinal))
                    .All(sample => sample.ContentPresenterForeground == "#DEDFD9"),
                "Unselected dropdown options use primary text like WebApp Dropdown.option");
            CheckSample(samples, "Generic", "Upload songs", "#050506", requirePresenter: true);
            CheckSample(samples, "Generic", "Add genre", "#6982C9", requirePresenter: true);
            CheckSample(samples, "GenrePicker", "Pop  ×", "#DEDFD9", requirePresenter: true);
            CheckSample(samples, "GenrePicker menu option", "Rock", "#DEDFD9", requirePresenter: true);
            CheckSample(samples, "GenrePicker menu option", "Pop", "#DEDFD9", requirePresenter: true);
            Check(
                Math.Abs(samples.Single(sample => sample.Element == "GenrePicker menu option" && sample.Text == "Pop")
                    .EffectiveOpacity!.Value - 0.4) < 0.01,
                "Selected genre stays visible and disabled at the Web dropdown opacity");

            Console.WriteLine($"PASS: rendered text and button presenter colors recorded in {outputPath}");
        }

        static void CaptureTextBlocks(string scope, Control root, ICollection<ColorSample> samples)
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

        static void CaptureButtons(string scope, Control root, ICollection<ColorSample> samples,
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

        static void CaptureComboBoxes(string scope, Control root, ICollection<ColorSample> samples)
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

        static void CaptureComboTrigger(string scope, ComboBox comboBox, ICollection<ColorSample> samples)
        {
            var presenter = comboBox.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();
            samples.Add(new ColorSample($"{scope} {comboBox.Name}",
                (comboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? comboBox.PlaceholderText,
                ColorOf(comboBox.Foreground), presenter == null ? null : ColorOf(presenter.Foreground),
                presenter == null ? null : ColorOf(presenter.Background),
                presenter == null ? EffectiveOpacity(comboBox) : EffectiveOpacity(presenter), comboBox.IsEnabled));
        }

        static ComboBoxItem CaptureSelectedComboItem(Window window, ComboBox comboBox, string itemText,
            ICollection<ColorSample> samples)
        {
            PageInteractionChecks.Click(window, comboBox);
            Wait(window, () => comboBox.IsDropDownOpen);
            var popup = comboBox.GetVisualDescendants().OfType<Popup>().Single();
            var surface = (Border)popup.Child!;
            var origin = surface.PointToScreen(default);
            var triggerBottom = comboBox.PointToScreen(new Point(0, comboBox.Bounds.Height));
            Check(Math.Abs(surface.Bounds.Width - comboBox.Bounds.Width) <= 1
                    && Math.Abs(origin.X - triggerBottom.X) <= 1,
                $"{comboBox.Name} popup fits the width and left edge of its trigger");
            Check(Math.Abs(origin.Y - triggerBottom.Y - 8) <= 1 && surface.Padding == new Thickness(8),
                $"{comboBox.Name} popup uses the web gap and inset (gap {origin.Y - triggerBottom.Y}, inset {surface.Padding})");
            Check(ColorOf(surface.Background) == ColorOf(comboBox.Background),
                $"{comboBox.Name} popup uses the filter surface color");
            var chevron = comboBox.GetVisualDescendants().OfType<PathIcon>().Single(icon => icon.Name == "DropDownGlyph");
            var iconCenter = chevron.TranslatePoint(new Point(chevron.Bounds.Width / 2, chevron.Bounds.Height / 2), comboBox)!.Value.X;
            Check(Math.Abs(comboBox.Bounds.Width - iconCenter - 28) <= 1,
                $"{comboBox.Name} chevron uses the web inset ({comboBox.Bounds.Width - iconCenter})");
            CheckChevronDirection(comboBox, chevron, pointsUp: true);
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
            CheckChevronDirection(comboBox, chevron, pointsUp: false);
            return item;
        }

        // Like the web, the open chevron is the closed glyph rotated by 180 degrees. The headless clock does not run
        // transitions, so the direction is read from the styled transform rather than the animated one.
        static void CheckChevronDirection(ComboBox comboBox, PathIcon chevron, bool pointsUp)
        {
            var geometry = chevron.Data!;
            var bounds = geometry.Bounds;
            var centerX = bounds.Center.X;
            var isGlyphDown = geometry.FillContains(new Point(centerX, bounds.Bottom - 0.5))
                && !geometry.FillContains(new Point(centerX, bounds.Top + 0.5));
            var transform = chevron.GetBaseValue(Visual.RenderTransformProperty);
            var verticalScale = transform.HasValue && transform.Value != null ? transform.Value.Value.M22 : 1;

            Check(isGlyphDown && (verticalScale < 0) == pointsUp,
                $"{comboBox.Name} chevron tip matches its open state");
        }

        // The Music genre filter: secondary trigger text, a search the size of an option, and the chosen option raised.
        static void CheckGenreFilterDropdown(Window window, SearchableDropdown filter)
        {
            var trigger = filter.FindControl<Button>("Trigger")!;
            var value = filter.FindControl<TextBlock>("TriggerText")!;
            Check(value.Text == "All genres" && ColorOf(value.Foreground) == "#B8BDC1",
                "The genre filter trigger shows All genres in secondary text");

            PageInteractionChecks.Click(window, trigger);
            var options = filter.FindControl<ItemsControl>("OptionList")!;
            Wait(window, () => filter.IsOpen && options.GetVisualDescendants().OfType<Button>().Any(button => button.Bounds.Height > 0));
            SettleMotion();
            var search = filter.FindControl<Border>("SearchBox")!;
            var input = filter.FindControl<TextBox>("SearchInput")!;
            var buttons = options.GetVisualDescendants().OfType<Button>().ToArray();
            var allGenres = buttons.First();
            var allGenresPresenter = allGenres.GetVisualDescendants().OfType<ContentPresenter>().First();
            Check(Math.Abs(search.Bounds.Height - allGenres.Bounds.Height) < 0.5,
                "The genre search is as tall as a genre option");
            Check(input.IsFocused, "Opening the genre filter focuses its search");
            Check(allGenres.Classes.Contains("selected") && ColorOf(allGenresPresenter.Background) == "#18181B"
                    && ColorOf(allGenresPresenter.Foreground) == "#DEDFD9",
                "The chosen genre option keeps the raised background and primary text");

            input.Text = "ro";
            VisualHarness.Pump(window);
            var labels = options.GetVisualDescendants().OfType<Button>()
                .Select(button => AutomationProperties.GetName(button))
                .ToArray();
            Check(labels.Skip(1).All(label => label != null && label.Contains("ro", StringComparison.OrdinalIgnoreCase)),
                "Typing in the genre search keeps the matching genres");
            input.Text = string.Empty;
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Wait(window, () => !filter.IsOpen);
        }

        static void CheckInlineGenreDropdown()
        {
            var picker = new GenrePicker
            {
                IsInline = true,
                IconOnly = true,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
            };
            picker.SetOptions(new[] { "Pop", "Rock" }.Concat(Enumerable.Range(1, 15).Select(index => $"Genre {index}"))
                .Select(genre => new Musify.Native.Core.Models.Tracks.AvailableGenre(genre, Array.Empty<string>())));
            picker.SetSelected(["Pop"]);
            var window = new Window
            {
                Width = 520,
                Height = 650,
                Content = new Border { Padding = new Thickness(32), Child = picker }
            };
            window.Show();
            VisualHarness.Pump(window);

            Button FindTrigger() => picker.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Add genre");

            var trigger = FindTrigger();
            trigger.Focus();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            var menu = (MenuFlyout)trigger.Flyout!;
            Wait(window, () => menu.IsOpen);
            SettleMotion();
            var selected = menu.Items.OfType<MenuItem>().Single(item => item.Header as string == "Pop");
            var presenter = selected.GetVisualAncestors().OfType<MenuFlyoutPresenter>().Single();
            var menuTopRight = presenter.PointToScreen(new Point(presenter.Bounds.Width, 0));
            var triggerBottomRight = trigger.PointToScreen(new Point(trigger.Bounds.Width, trigger.Bounds.Height));
            Check(trigger.Bounds.Size == new Size(24, 24) && Math.Abs(presenter.Bounds.Width - 220) <= 1,
                "Inline genre trigger and menu use their web widths");
            Check(Math.Abs(menuTopRight.X - triggerBottomRight.X) <= 1 && Math.Abs(menuTopRight.Y - triggerBottomRight.Y - 8) <= 1,
                "Inline genre menu drops below and aligns to the right edge of the plus button");
            Check(presenter.Bounds.Height <= 416 && !selected.IsEnabled,
                "Inline genre menu caps its height and keeps already selected options disabled");
            var rock = menu.Items.OfType<MenuItem>().Single(item => item.Header as string == "Rock");
            var popupRoot = TopLevel.GetTopLevel(rock)!;
            var rockCenter = rock.TranslatePoint(new Point(rock.Bounds.Width / 2, rock.Bounds.Height / 2), popupRoot)!.Value;
            popupRoot.MouseMove(rockCenter, RawInputModifiers.None);
            popupRoot.MouseDown(rockCenter, MouseButton.Left);
            popupRoot.MouseUp(rockCenter, MouseButton.Left);
            VisualHarness.Pump(window);
            Check(picker.SelectedGenres.SequenceEqual(new[] { "Pop", "Rock" }) && !menu.IsOpen,
                "Selecting a genre adds it and closes the inline dropdown");
            Check(FindTrigger().IsFocused, "The inline dropdown restores focus to the plus button after selection");
            window.Close();
        }

        // Lets the menu enter animation finish before its geometry is measured.
        static void SettleMotion()
        {
            var started = Environment.TickCount64;
            while (Environment.TickCount64 - started < 240)
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Thread.Sleep(8);
            }
        }

        static IEnumerable<ComboBoxItem> FindPopupItems(ComboBox comboBox)
        {
            var direct = comboBox.GetVisualDescendants().OfType<ComboBoxItem>().ToArray();
            if (direct.Length > 0)
                return direct;

            var popup = comboBox.GetVisualDescendants().OfType<Popup>().FirstOrDefault();
            return popup?.Child is Control child
                ? child.GetVisualDescendants().OfType<ComboBoxItem>()
                : [];
        }

        static void CaptureComboItem(ComboBox comboBox, ComboBoxItem item, ContentPresenter presenter,
            string state, ICollection<ColorSample> samples)
        {
            samples.Add(new ColorSample($"ComboBoxItem {comboBox.Name} {state}", item.Content?.ToString(),
                ColorOf(item.Foreground), ColorOf(presenter.Foreground), ColorOf(presenter.Background),
                EffectiveOpacity(presenter), item.IsEnabled));
        }

        static double EffectiveOpacity(Control control) =>
            control.GetVisualAncestors()
                .OfType<Control>()
                .Append(control)
                .Aggregate(1d, (value, ancestor) => value * ancestor.Opacity);

        static void CheckSample(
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

        static void CheckSelectedComboItem(IReadOnlyCollection<ColorSample> samples, string comboName,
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

        static void CheckDisabledComboOpacity(
            IReadOnlyCollection<ColorSample> samples,
            string scope,
            double expected)
        {
            var sample = samples.FirstOrDefault(item => item.Element.StartsWith(scope, StringComparison.OrdinalIgnoreCase));
            Check(sample != null && sample.IsEnabled == false, $"Disabled ComboBox sample exists for {scope}");
            Check(Math.Abs(sample!.EffectiveOpacity.GetValueOrDefault(1) - expected) < 0.01,
                $"{scope} effective opacity is {sample.EffectiveOpacity}; expected {expected:0.0}");
        }

        static string? ColorOf(IBrush? brush) => brush switch
        {
            ISolidColorBrush solid => FormatColor(solid.Color),
            null => null,
            _ => brush.ToString()
        };

        static string FormatColor(Color color) => color.A == byte.MaxValue
            ? $"#{color.R:X2}{color.G:X2}{color.B:X2}"
            : color.ToString();

        static void Wait(Window window, Func<bool> ready)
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

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
