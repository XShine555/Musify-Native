using System.Collections;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.Localization;
using Musify.Native.Pages.Albums;
using Musify.Native.Shared.Components;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Albums
{
    static class AlbumContextChecks
    {
        sealed record MenuStyleSample(string Element, string? Text, string? ControlForeground,
            string? TextForeground, string? PresenterForeground, string? Background, double EffectiveOpacity,
            double FontSize, double Height, double Width, string? IconKind, double? IconSize, string? TextTrimming);

        sealed record MenuVisualSample(string ParentText, string Type, string? Name, string? Text,
            double X, double Y, double Width, double Height);

        sealed record SubmenuSurfaceSample(string? PopupType, string? ChildType, string? BorderName,
            string? Background, string? Bounds);

        public static void Run(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            fixture.AllowAlbumPlaylistWrites();
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);

            var albumViewModel = fixture.ViewModel.Library.Albums[0];
            var album = albumViewModel.Album
                ?? throw new InvalidOperationException("The fixture did not load its owned album.");

            PageInteractionChecks.Navigate(window, view, 1360, "Albums");
            var page = (AlbumsPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var card = page.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.DataContext == albumViewModel &&
                                  button.Classes.Contains("library-gallery-card"));

            Click(window, card);
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Clicking an album card opens its actions menu without navigating to album details");
            var contextMenu = card.ContextMenu;
            Check(contextMenu != null && contextMenu.IsOpen, "Clicking an album card opens its context menu");

            Wait(window, () => contextMenu!.Opacity >= 0.999);
            var menuItems = Flatten(contextMenu!.Items).ToArray();
            var menuSamples = CaptureMenuStyles(contextMenu, menuItems);
            var menuVisuals = CaptureMenuVisuals(menuItems);
            Directory.CreateDirectory(directory);
            var diagnosticsPath = Path.Combine(directory, "album-menu-style-diagnostics.json");
            File.WriteAllText(diagnosticsPath, JsonSerializer.Serialize(new { Styles = menuSamples, Visuals = menuVisuals },
                new JsonSerializerOptions { WriteIndented = true }));
            CaptureTopLevel(TopLevel.GetTopLevel(contextMenu) ?? window, directory, "album-context-popup");

            Check(menuItems.Any(item => MenuHeaderText(item) == UiText.AlbumPlayNext && !item.IsEnabled),
                "Play next remains visibly disabled like the WebApp action");
            Check(menuItems.Any(item => MenuHeaderText(item) == UiText.AlbumAddToQueue && !item.IsEnabled),
                "Add to queue remains visibly disabled like the WebApp action");
            Check(menuItems.Any(item => MenuHeaderText(item) == UiText.AddAlbumToPlaylist && item.IsEnabled),
                "Adding an album to a playlist is the supported menu action");
            WriteFocusDiagnostics(window, contextMenu, menuItems, directory, "album-menu-focus-diagnostics");

            CheckMenuStyle(menuSamples, "ContextMenu", null, background: "#222227", foreground: null, opacity: null,
                fontSize: null, height: null);
            CheckMenuStyle(menuSamples, "MenuItem", UiText.AddAlbumToPlaylist, foreground: "#B8BDC1", fontSize: 12,
                height: 36, background: null, opacity: null);
            CheckMenuStyle(menuSamples, "MenuItem", UiText.AlbumPlayNext, foreground: "#B8BDC1", opacity: 0.48,
                fontSize: 12, height: 36, background: null);
            CheckMenuStyle(menuSamples, "MenuItem", UiText.AlbumAddToQueue, foreground: "#B8BDC1", opacity: 0.48,
                fontSize: 12, height: 36, background: null);
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == UiText.AddAlbumToPlaylist &&
                                            sample.TextTrimming == "CharacterEllipsis"),
                "Long playlist action labels use Web-style end ellipsis instead of hard clipping");
            Check(menuSamples.Any(sample => sample.Element == "ContextMenu" && Math.Abs(sample.Width - 240) < 1),
                "Album context menu width matches the WebApp 240 px menu");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == UiText.AlbumPlayNext &&
                                            sample.IconKind == "QueuePlayNext"),
                "Disabled Play next action uses the matching packaged icon");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == UiText.AlbumAddToQueue &&
                                            sample.IconKind == "QueueAdd"),
                "Disabled Add to queue action uses the matching packaged icon");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == UiText.AlbumPlayNext &&
                                            sample.IconSize == 18) &&
                  menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == UiText.AlbumAddToQueue &&
                                            sample.IconSize == 18),
                "Unavailable actions use 18 px menu icons");

            var playlistActionText = menuVisuals.FirstOrDefault(node =>
                node.ParentText == UiText.AddAlbumToPlaylist &&
                (node.Type == nameof(TextBlock) || node.Type == "AccessText") &&
                node.Text == UiText.AddAlbumToPlaylist);
            var trailingSubmenuGlyph = menuVisuals.FirstOrDefault(node =>
                node.ParentText == UiText.AddAlbumToPlaylist &&
                (node.Type.Contains("Path", StringComparison.OrdinalIgnoreCase) ||
                 node.Name?.Contains("SubMenu", StringComparison.OrdinalIgnoreCase) == true ||
                 node.Name?.Contains("Arrow", StringComparison.OrdinalIgnoreCase) == true) &&
                playlistActionText != null && node.X >= playlistActionText.X + playlistActionText.Width);
            Check(trailingSubmenuGlyph != null,
                "Playlist action keeps the Fluent submenu glyph on the right of the label");
            VisualHarness.Capture(window, directory, "album-context-menu-1360");

            var menuTopLevel = TopLevel.GetTopLevel(contextMenu) ?? window;
            menuTopLevel.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            VisualHarness.Pump(window);
            WaitForClose(contextMenu);
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Escape leaves the user on the album gallery");
            Check(fixture.ViewModel.Library.SelectedCollection == null,
                "Opening and dismissing an album menu does not open an album collection");
            Check(fixture.AlbumPlaylistWrites.Count == 0, "Dismissing the menu does not send an album playlist write");

            Click(window, card);
            var reopenedMenu = card.ContextMenu;
            Check(reopenedMenu != null && reopenedMenu.IsOpen, "The album menu can be reopened for the supported action");
            var addToPlaylist = Flatten(reopenedMenu!.Items)
                .Single(item => MenuHeaderText(item) == UiText.AddAlbumToPlaylist);
            var playlist = fixture.ViewModel.Library.Playlists.First(item => item.Playlist != null).Playlist!;
            var playlistItem = addToPlaylist.Items.OfType<MenuItem>()
                .Single(item => MenuHeaderText(item) == fixture.ViewModel.Library.Playlists
                    .First(model => model.Playlist?.Id == playlist.Id)
                    .Title);
            Click(window, addToPlaylist);
            Wait(window, () => addToPlaylist.IsSubMenuOpen && playlistItem.IsEffectivelyVisible);
            MovePointer(window, playlistItem);
            WriteFocusDiagnostics(window, reopenedMenu, Flatten(reopenedMenu.Items).ToArray(), directory,
                "album-playlist-focus-diagnostics");

            Wait(window, () => reopenedMenu.Opacity >= 0.999);
            var submenuSamples = CaptureMenuStyles(reopenedMenu, Flatten(reopenedMenu.Items).ToArray());
            var submenuVisuals = CaptureMenuVisuals(Flatten(reopenedMenu.Items).ToArray());
            var submenuSurface = CaptureSubmenuSurface(addToPlaylist);
            var submenuDiagnosticsPath = Path.Combine(directory, "album-playlist-submenu-diagnostics.json");
            File.WriteAllText(submenuDiagnosticsPath, JsonSerializer.Serialize(
                new { Styles = submenuSamples, Visuals = submenuVisuals, Surface = submenuSurface },
                new JsonSerializerOptions { WriteIndented = true }));
            CaptureTopLevel(TopLevel.GetTopLevel(playlistItem) ?? window, directory, "album-playlist-submenu-popup");
            Check(submenuSurface.Background == "#222227",
                $"Playlist submenu surface background is {submenuSurface.Background ?? "unset"}; expected #222227");
            CheckMenuStyle(submenuSamples, "MenuItem", playlist.Name, foreground: "#DEDFD9", background: "#1B1B1F",
                fontSize: 14, height: 40, opacity: null);

            var submenuTopLevel = TopLevel.GetTopLevel(playlistItem) ?? window;
            submenuTopLevel.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            VisualHarness.Pump(window);
            Check(!addToPlaylist.IsSubMenuOpen && reopenedMenu.IsOpen,
                "Escape closes the playlist submenu while keeping the album menu open");
            (TopLevel.GetTopLevel(reopenedMenu) ?? window).KeyPress(
                Key.Escape,
                RawInputModifiers.None,
                PhysicalKey.Escape,
                null);
            VisualHarness.Pump(window);
            WaitForClose(reopenedMenu);
            Check(fixture.AlbumPlaylistWrites.Count == 0,
                "Dismissing both menu levels does not send an album playlist write");

            Click(window, card);
            reopenedMenu = card.ContextMenu;
            addToPlaylist = Flatten(reopenedMenu!.Items)
                .Single(item => MenuHeaderText(item) == UiText.AddAlbumToPlaylist);
            playlistItem = addToPlaylist.Items.OfType<MenuItem>().Single(item => MenuHeaderText(item) == playlist.Name);
            Click(window, addToPlaylist);
            Wait(window, () => addToPlaylist.IsSubMenuOpen && playlistItem.IsEffectivelyVisible);
            Click(window, playlistItem);
            Wait(window, () => fixture.AlbumPlaylistWrites.Count == 1 && !fixture.ViewModel.IsLoading);
            Check(fixture.AlbumPlaylistWrites.Single() == new AlbumPlaylistWrite(playlist.Id, VisualFixture.AlbumFixtureTrack.Id),
                "Adding an album posts its track to the selected playlist");
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Adding an album to a playlist leaves the album gallery open");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
            Console.WriteLine(
                "PASS: Album actions open on click, dismiss on Escape, and add individual tracks to the selected playlist.");
        }

        static IEnumerable<MenuItem> Flatten(IEnumerable items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                yield return item;

                foreach (var nested in Flatten(item.Items))
                    yield return nested;
            }
        }

        static string? MenuHeaderText(MenuItem item) => item.Header switch
        {
            string text => text,
            TextBlock block => block.Text,
            Control control => control.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text,
            _ => null
        };

        static List<MenuStyleSample> CaptureMenuStyles(ContextMenu menu, IEnumerable<MenuItem> items)
        {
            var samples = new List<MenuStyleSample>();
            var rootBorder = menu.GetVisualDescendants().OfType<Border>().FirstOrDefault();
            samples.Add(new MenuStyleSample("ContextMenu", null, null, null, null,
                rootBorder == null ? null : ColorOf(rootBorder.Background),
                EffectiveOpacity(menu), 0, menu.Bounds.Height, menu.Bounds.Width, null, null, null));

            foreach (var item in items)
            {
                var text = MenuHeaderText(item);
                var textBlock = item.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault();
                var presenter = item.GetVisualDescendants().OfType<ContentPresenter>().FirstOrDefault();
                var rowBorder = item.GetVisualDescendants().OfType<Border>().FirstOrDefault();
                var iconKind = (item.Icon as MusifyIcon)?.Kind;
                samples.Add(new MenuStyleSample("MenuItem", text, null,
                    textBlock == null ? null : ColorOf(textBlock.Foreground),
                    presenter == null ? null : ColorOf(presenter.Foreground),
                    rowBorder == null ? null : ColorOf(rowBorder.Background),
                    EffectiveOpacity(item), textBlock?.FontSize ?? 0,
                    item.Bounds.Height, item.Bounds.Width, iconKind,
                    (item.Icon as MusifyIcon)?.Size,
                    textBlock?.TextTrimming.ToString()));
            }

            return samples;
        }

        static List<MenuVisualSample> CaptureMenuVisuals(IEnumerable<MenuItem> items)
        {
            var samples = new List<MenuVisualSample>();
            foreach (var item in items)
            {
                var parentText = MenuHeaderText(item) ?? string.Empty;
                foreach (var visual in item.GetVisualDescendants())
                {
                    var point = visual.TranslatePoint(new Point(0, 0), item);
                    if (point == null)
                        continue;

                    var control = visual as Control;
                    samples.Add(new MenuVisualSample(parentText, visual.GetType().Name, control?.Name,
                        (visual as TextBlock)?.Text, point.Value.X, point.Value.Y, visual.Bounds.Width,
                        visual.Bounds.Height));
                }
            }

            return samples;
        }

        static void WriteFocusDiagnostics(Window window, ContextMenu menu, IEnumerable<MenuItem> items,
            string directory, string name)
        {
            var focused = window.FocusManager?.GetFocusedElement();
            var topLevel = TopLevel.GetTopLevel(menu);
            var diagnostics = new
            {
                FocusedElement = focused?.GetType().Name,
                FocusedName = (focused as Control)?.Name,
                FocusedIsMenuItem = focused is MenuItem,
                MenuOpen = menu.IsOpen,
                MenuIsFocused = menu.IsFocused,
                MenuTopLevelType = topLevel?.GetType().Name,
                MenuTopLevelIsFocused = topLevel?.IsFocused,
                Items = items.Select(item => new
                {
                    Header = MenuHeaderText(item),
                    item.IsEnabled,
                    item.IsFocused,
                    item.IsSubMenuOpen,
                    item.IsEffectivelyVisible,
                    item.Focusable
                }).ToArray()
            };

            File.WriteAllText(Path.Combine(directory, name + ".json"), JsonSerializer.Serialize(diagnostics,
                new JsonSerializerOptions { WriteIndented = true }));
        }

        static SubmenuSurfaceSample CaptureSubmenuSurface(MenuItem menuItem)
        {
            var popup = menuItem.GetVisualDescendants().OfType<Popup>().FirstOrDefault(item => item.IsOpen);
            var child = popup?.Child as Control;
            var border = child is Border surface
                ? surface
                : child?.GetVisualDescendants().OfType<Border>().FirstOrDefault();
            return new SubmenuSurfaceSample(popup?.GetType().Name, child?.GetType().Name, border?.Name,
                border == null ? null : ColorOf(border.Background), border?.Bounds.Size.ToString());
        }

        static void CheckMenuStyle(IReadOnlyCollection<MenuStyleSample> samples, string element, string? text,
            string? foreground, string? background, double? opacity,
            double? fontSize, double? height)
        {
            var sample = samples.FirstOrDefault(item => item.Element == element && item.Text == text);
            Check(sample != null, $"Menu style sample exists for {element} '{text}'");
            var actualForeground = sample!.TextForeground ?? sample.PresenterForeground ?? sample.ControlForeground;
            if (foreground != null)
                Check(string.Equals(actualForeground, foreground, StringComparison.OrdinalIgnoreCase),
                    $"Menu '{text}' foreground is {actualForeground ?? "unset"}; expected {foreground}");
            if (background != null)
                Check(string.Equals(sample.Background, background, StringComparison.OrdinalIgnoreCase),
                    $"Menu '{text ?? "surface"}' background is {sample.Background ?? "unset"}; expected {background}");
            if (opacity != null)
                Check(Math.Abs(sample.EffectiveOpacity - opacity.Value) < 0.02,
                    $"Menu '{text}' effective opacity is {sample.EffectiveOpacity:0.00}; expected {opacity:0.00}");
            if (fontSize != null)
                Check(Math.Abs(sample.FontSize - fontSize.Value) < 0.5,
                    $"Menu '{text}' font size is {sample.FontSize:0.0}; expected {fontSize:0.0}");
            if (height != null)
                Check(Math.Abs(sample.Height - height.Value) < 1,
                    $"Menu '{text}' row height is {sample.Height:0.0}; expected {height:0.0}");
        }

        static double EffectiveOpacity(Control control) =>
            control.GetVisualAncestors()
                .OfType<Control>()
                .Append(control)
                .Aggregate(1d, (value, ancestor) => value * ancestor.Opacity);

        static string? ColorOf(IBrush? brush) => brush switch
        {
            SolidColorBrush solid when solid.Color.A == byte.MaxValue =>
                $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}",
            SolidColorBrush solid => solid.Color.ToString(),
            null => null,
            _ => brush.ToString()
        };

        static void Click(Window window, Control control)
        {
            var topLevel = TopLevel.GetTopLevel(control) ?? window;
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                topLevel)!.Value;
            topLevel.MouseMove(point, RawInputModifiers.None);
            topLevel.MouseDown(point, MouseButton.Left);
            topLevel.MouseUp(point, MouseButton.Left);

            VisualHarness.Pump(window);
        }

        static void MovePointer(Window window, Control control)
        {
            var topLevel = TopLevel.GetTopLevel(control) ?? window;
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                topLevel)!.Value;
            topLevel.MouseMove(point, RawInputModifiers.None);
            VisualHarness.Pump(window);
        }

        static void CaptureTopLevel(TopLevel topLevel, string directory, string name)
        {
            topLevel.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            var size = topLevel.ClientSize;
            using var frame = new Avalonia.Media.Imaging.RenderTargetBitmap(
                new PixelSize(Math.Max(1, (int)size.Width), Math.Max(1, (int)size.Height)), new Vector(96, 96));
            frame.Render(topLevel);

            frame.Save(Path.Combine(directory, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        }

        static void WaitForClose(ContextMenu menu)
        {
            if (!menu.IsOpen)
                return;

            Check(!menu.IsHitTestVisible, "Escape starts dismissing the album menu");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            menu.Closed += OnClosed;
            try
            {
                Dispatcher.UIThread.MainLoop(timeout.Token);
            }
            finally
            {
                menu.Closed -= OnClosed;
            }

            Check(!menu.IsOpen, "The album menu closes after the exit transition");

            void OnClosed(object? sender, EventArgs eventArgs) => timeout.Cancel();
        }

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

            throw new InvalidOperationException("Album context fixture did not finish loading.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
