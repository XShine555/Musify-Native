using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Pages.Editors;
using Musify.Native.Shared.Components;

namespace Musify.Native.VisualTests.Controls
{
    static class InteractionChecks
    {
        public static void Run(string outputDirectory)
        {
            foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
            {
                Application.Current!.RequestedThemeVariant = theme;
                using var fixture = new VisualFixture(VisualState.Filled);
                var root = new MainView(fixture.Composition);
                var window = new Window { Width = 1360, Height = 844, Content = root };
                window.Show();
                VisualHarness.Pump(window);

                var search = root.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
                var initialPosition = search.TranslatePoint(default, window);
                var initialBounds = search.Bounds;
                var presenter = search.GetVisualDescendants().OfType<TextPresenter>().Single();
                var border = search.GetVisualDescendants()
                    .OfType<Border>()
                    .Single(control => control.Name == "PART_BorderElement");
                var initialTextPosition = presenter.TranslatePoint(default, window);

                window.MouseMove(search.TranslatePoint(new Point(30, 22), window)!.Value, RawInputModifiers.None);
                window.MouseDown(search.TranslatePoint(new Point(30, 22), window)!.Value, MouseButton.Left);
                window.MouseUp(search.TranslatePoint(new Point(30, 22), window)!.Value, MouseButton.Left);
                window.KeyTextInput("canción 日本語");
                VisualHarness.Pump(window);
                Check(search.Text == "canción 日本語", "Typing accepts accented and non-Latin input");
                Check(
                    search.Bounds == initialBounds && search.TranslatePoint(default, window) == initialPosition,
                    "Typing keeps the search field size and position");
                Check(
                    presenter.TranslatePoint(default, window) == initialTextPosition,
                    "Focus does not shift the text inset or baseline");
                Check(
                    border.BorderThickness == search.BorderThickness
                        && border.Background?.ToString() == search.Background?.ToString(),
                    $"Pointer focus preserves the field surface and border: actual={border.BorderThickness}/{border.Background}, expected={search.BorderThickness}/{search.Background}");
                Check(
                    search.SelectionBrush?.ToString() == (theme == ThemeVariant.Dark ? "#ff0337a2" : "#ff3165cf"),
                    "Selection uses the reference's browser highlight");

                search.SelectAll();
                window.KeyTextInput("midnight");
                VisualHarness.Pump(window);
                Check(search.Text == "midnight", "Typing replaces the selected text");
                Save(window, outputDirectory, $"native-input-writing-{theme}");
                search.SelectAll();
                Save(window, outputDirectory, $"native-input-selected-{theme}");

                // The debounced search navigates away and would close a dialog opened before it fires.
                var searchStarted = Environment.TickCount64;
                while (root.FindControl<ContentControl>("PageHost")!.Content is not Musify.Native.Pages.Search.SearchPage
                    && Environment.TickCount64 - searchStarted < 5000)
                {
                    VisualHarness.Pump(window);
                    Thread.Sleep(5);
                }

                Check(root.FindControl<ContentControl>("PageHost")!.Content is Musify.Native.Pages.Search.SearchPage,
                    "Typing in the top bar opens search");

                fixture.ViewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
                VisualHarness.Pump(window);
                var editor = (PlaylistEditorPage)root.FindControl<ContentControl>("DialogHost")!.Content!;
                var name = editor.FindControl<TextBox>("NameInput")!;
                var description = editor.FindControl<TextBox>("DescriptionInput")!;

                name.Focus(NavigationMethod.Tab);
                window.KeyTextInput("Night drive");
                VisualHarness.Pump(window);
                Check(name.Text == "Night drive", "Keyboard focus edits the playlist name");

                description.Focus(NavigationMethod.Tab);
                window.KeyTextInput("First line\nSecond line");
                VisualHarness.Pump(window);
                Check(description.Text == "First line\nSecond line",
                    $"Multiline descriptions preserve line breaks ({theme}, focused={description.IsFocused}, visible={description.IsEffectivelyVisible}, enabled={description.IsEffectivelyEnabled}, focus={TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement()}, text='{description.Text?.Replace("\r", "\\r").Replace("\n", "\\n")}')");
                Save(window, outputDirectory, $"native-input-multiline-{theme}");

                fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
                VisualHarness.Pump(window);

                var primary = root.GetVisualDescendants()
                    .OfType<Button>()
                    .First(button => button.IsEffectivelyVisible && button.Classes.Contains("primary-action"));
                var content = primary.GetVisualDescendants()
                    .OfType<ContentPresenter>()
                    .First(control => control.Name == "PART_ContentPresenter");
                var buttonBounds = primary.Bounds;
                var buttonPoint = primary.TranslatePoint(
                    new Point(primary.Bounds.Width / 2, primary.Bounds.Height / 2),
                    window)!.Value;

                window.MouseMove(buttonPoint, RawInputModifiers.None);
                VisualHarness.Pump(window);
                Check(
                    StyledBackground(content) == Brush(primary, "Musify.Brush.Accent.Primary.Hover"),
                    "Primary button hover brightens like the web's hover filter");
                window.MouseDown(buttonPoint, MouseButton.Left);
                VisualHarness.Pump(window);
                Check(
                    StyledBackground(content) == Brush(primary, "Musify.Brush.Accent.Primary.Pressed")
                        && primary.Bounds == buttonBounds,
                    "Pressed buttons darken like the web's active filter and keep their size");
                Save(window, outputDirectory, $"native-button-pressed-{theme}");

                window.MouseMove(new Point(1, 1), RawInputModifiers.None);
                window.MouseUp(new Point(1, 1), MouseButton.Left);
                window.Close();
                root.DisposeAsync().CompleteSynchronously();
            }

            VerifyButtonAndSelectStates();
            VerifySearchDebounce();
            Console.WriteLine("PASS: Input focus, text selection, multilingual typing, multiline fields and button states in both themes.");
        }

        static void VerifyButtonAndSelectStates()
        {
            var panel = new StackPanel { Margin = new Thickness(32), Spacing = 16 };
            foreach (var kind in new[] { "primary-action", "secondary-action", "icon-button", "text-action" })
                panel.Children.Add(new Button { Content = "Example", Classes = { kind }, Width = 160, Height = 40 });
            var select = new ComboBox
            {
                ItemsSource = new[] { "All genres", "Pop", "Rock" },
                SelectedIndex = 0,
                Width = 200,
                Height = 44
            };

            panel.Children.Add(select);
            var window = new Window { Width = 480, Height = 600, Content = new UserControl { Content = panel } };
            window.Show();
            VisualHarness.Pump(window);

            foreach (var button in panel.Children.OfType<Button>())
            {
                var content = button.GetVisualDescendants()
                    .OfType<ContentPresenter>()
                    .Single(item => item.Name == "PART_ContentPresenter");
                var point = button.TranslatePoint(new Point(60, 20), window)!.Value;
                var bounds = button.Bounds;

                var expectedHover = button.Classes.Contains("primary-action")
                    ? Brush(button, "Musify.Brush.Accent.Primary.Hover")
                    : button.Classes.Contains("secondary-action")
                        ? Brush(button, "Musify.Brush.Background.OnRaised.Hover")
                        : button.Classes.Contains("icon-button")
                            ? Brush(button, "Musify.Brush.Background.Hover")
                            : button.Background?.ToString();
                var expectedPressed = button.Classes.Contains("primary-action")
                    ? Brush(button, "Musify.Brush.Accent.Primary.Pressed")
                    : button.Classes.Contains("secondary-action")
                        ? Brush(button, "Musify.Brush.Background.OnRaised.Pressed")
                        : expectedHover;

                window.MouseMove(point, RawInputModifiers.None);
                VisualHarness.Pump(window);
                Check(
                    StyledBackground(content) == expectedHover,
                    button.Classes + " hover surface matches the web");

                window.MouseDown(point, MouseButton.Left);
                VisualHarness.Pump(window);
                Check(
                    StyledBackground(content) == expectedPressed && button.Bounds == bounds,
                    button.Classes + " pressed state matches the web surface and keeps its dimensions");

                window.MouseMove(new Point(1, 1), RawInputModifiers.None);
                window.MouseUp(new Point(1, 1), MouseButton.Left);
                VisualHarness.Pump(window);

                if (button.Classes.Contains("primary-action") || button.Classes.Contains("secondary-action"))
                {
                    button.IsEnabled = false;
                    VisualHarness.Pump(window);
                    Check(
                        StyledBackground(content) == button.Background?.ToString()
                            && content.Foreground?.ToString() == button.Foreground?.ToString(),
                        "Disabled actions retain their authored web colors while remaining inert");
                    button.IsEnabled = true;
                }
            }

            var initial = select.Bounds;
            var selectBackground = select.Background?.ToString();
            window.MouseMove(select.TranslatePoint(new Point(60, 22), window)!.Value, RawInputModifiers.None);
            VisualHarness.Pump(window);
            Check(
                select.Background?.ToString() == selectBackground,
                "Dropdown hover does not introduce a Fluent-only surface");

            select.Focus(NavigationMethod.Tab);
            VisualHarness.Pump(window);
            var border = select.GetVisualDescendants()
                .OfType<Border>()
                .First(item => item.Name == "Background");
            Check(
                select.Bounds == initial
                    && border.BorderThickness == select.BorderThickness
                    && border.Background?.ToString() == selectBackground,
                "Keyboard focus does not resize dropdowns or add an inset border");
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            VisualHarness.Pump(window);
            Check(select.SelectedIndex == 1, "Dropdown keyboard selection remains functional");
            window.Close();
        }

        static void VerifySearchDebounce()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var topBar = new TopBar { DataContext = fixture.ViewModel };
            topBar.AttachBackgroundTasks(fixture.ViewModel.Background);
            var count = 0;
            topBar.SearchRequested += () => count++;
            var window = new Window { Width = 1360, Height = 120, Content = topBar };
            window.Show();
            VisualHarness.Pump(window);

            var input = topBar.FindControl<TextBox>("SearchInput")!;
            input.Focus();
            window.KeyTextInput("mid");
            VisualHarness.Pump(window);
            Check(count == 0, "Typing schedules search instead of navigating immediately");

            Thread.Sleep(180);
            VisualHarness.Pump(window);
            window.KeyTextInput("night");
            VisualHarness.Pump(window);
            Thread.Sleep(250);
            VisualHarness.Pump(window);
            Check(count == 0, "Further typing resets the search delay");

            var started = Environment.TickCount64;
            while (count == 0 && Environment.TickCount64 - started < 2000)
            {
                Thread.Sleep(5);
                VisualHarness.Pump(window);
            }

            Check(count == 1, "One search runs after typing settles");

            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            VisualHarness.Pump(window);
            Check(count == 1, "Enter uses the same delayed submission as the web");

            input.Clear();
            VisualHarness.Pump(window);
            Thread.Sleep(450);
            VisualHarness.Pump(window);
            Check(count == 1, "Clearing the input cancels a scheduled submission");
            window.Close();
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        static string Brush(Control control, string key)
        {
            var isFound = control.TryFindResource(key, control.ActualThemeVariant, out var resource);
            Check(isFound && resource is IBrush, $"Brush {key} exists");
            return resource?.ToString() ?? string.Empty;
        }

        // The headless clock does not advance brush transitions, so states are read from the styled target value.
        static string? StyledBackground(ContentPresenter presenter)
        {
            var value = presenter.GetBaseValue(ContentPresenter.BackgroundProperty);
            return value.HasValue ? value.Value?.ToString() : null;
        }

        static void Save(Window window, string directory, string name)
        {
            VisualHarness.Pump(window);
            using var bitmap = new RenderTargetBitmap(new PixelSize(1360, 844), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
        }
    }
}
