using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections;
using System.Text.Json;
using Native.Shared.Components;
using Native;
using Native.Core.Models.Albums;
using Native.Core.ViewModels;
using Native.Features.Albums;

namespace Native.VisualTests.Features.Albums
{
    internal static class AlbumContextChecks
    {
        private sealed record MenuStyleSample(string Element, string? Text, string? ControlForeground,
            string? TextForeground, string? PresenterForeground, string? Background, double EffectiveOpacity,
            double FontSize, double Height, double Width, string? IconKind, double? IconSize, string? TextTrimming);

        private sealed record MenuVisualSample(string ParentText, string Type, string? Name, string? Text,
            double X, double Y, double Width, double Height);

        private sealed record SubmenuSurfaceSample(string? PopupType, string? ChildType, string? BorderName,
            string? Background, string? Bounds);

        public static void Run(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);

            var album = new Album(Guid.Parse("10000000-0000-0000-0000-000000000001"), "Context fixture album",
                null, null, "layout-sample", 3, null, null, null, DateTime.UtcNow, DateTime.UtcNow, Array.Empty<Guid>());
            var albumViewModel = new CollectionViewModel(
                album.Title,
                album.Description,
                album.TrackCount,
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                album: album,
                playlist: null,
                mix: null,
                coverUrl: null,
                artistName: null);
            fixture.ViewModel.Library.Albums.Add(albumViewModel);
            fixture.ViewModel.Library.Collections.Add(albumViewModel);
            fixture.AllowAlbumPlaylistWrites();

            PageInteractionChecks.Navigate(window, view, 1360, "Albums");
            var page = (AlbumsPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var card = page.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.DataContext == albumViewModel &&
                                  button.Classes.Contains("library-gallery-card"));

            Click(window, card);
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Clicking an album card opens its actions menu without navigating to album details");
            var contextMenu = card.ContextMenu;
            Check(contextMenu is { IsOpen: true }, "Clicking an album card opens its context menu");

            var menuItems = Flatten(contextMenu!.Items).ToArray();
            var menuSamples = CaptureMenuStyles(contextMenu, menuItems);
            var menuVisuals = CaptureMenuVisuals(menuItems);
            Directory.CreateDirectory(directory);
            var diagnosticsPath = Path.Combine(directory, "album-menu-style-diagnostics.json");
            File.WriteAllText(diagnosticsPath, JsonSerializer.Serialize(new { Styles = menuSamples, Visuals = menuVisuals },
                new JsonSerializerOptions { WriteIndented = true }));
            CaptureTopLevel(TopLevel.GetTopLevel(contextMenu) ?? window, directory, "album-context-popup");

            Check(menuItems.Any(item => MenuHeaderText(item) == "Reproducir a continuación" && !item.IsEnabled),
                "Play next remains visibly disabled like the WebApp action");
            Check(menuItems.Any(item => MenuHeaderText(item) == "Añadir a la cola" && !item.IsEnabled),
                "Add to queue remains visibly disabled like the WebApp action");
            Check(menuItems.Any(item => MenuHeaderText(item) == "Añadir álbum a una playlist" && item.IsEnabled),
                "Adding an album to a playlist is the supported menu action");
            WriteFocusDiagnostics(window, contextMenu, menuItems, directory, "album-menu-focus-diagnostics");

            CheckMenuStyle(menuSamples, "ContextMenu", null, background: "#1E1E21", foreground: null, opacity: null,
                fontSize: null, height: null);
            CheckMenuStyle(menuSamples, "MenuItem", "Añadir álbum a una playlist", foreground: "#B8BDC1", fontSize: 12,
                height: 36, background: null, opacity: null);
            CheckMenuStyle(menuSamples, "MenuItem", "Reproducir a continuación", foreground: "#B8BDC1", opacity: 0.48,
                fontSize: 12, height: 36, background: null);
            CheckMenuStyle(menuSamples, "MenuItem", "Añadir a la cola", foreground: "#B8BDC1", opacity: 0.48,
                fontSize: 12, height: 36, background: null);
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == "Añadir álbum a una playlist" &&
                                            sample.TextTrimming == "CharacterEllipsis"),
                "Long playlist action labels use Web-style end ellipsis instead of hard clipping");
            Check(menuSamples.Any(sample => sample.Element == "ContextMenu" && Math.Abs(sample.Width - 240) < 1),
                "Album context menu width matches the WebApp 240 px menu");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == "Reproducir a continuación" &&
                                            sample.IconKind == "QueuePlayNext"),
                "Disabled Play next action uses the matching packaged icon");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == "Añadir a la cola" &&
                                            sample.IconKind == "QueueAdd"),
                "Disabled Add to queue action uses the matching packaged icon");
            Check(menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == "Reproducir a continuación" &&
                                            sample.IconSize == 18) &&
                  menuSamples.Any(sample => sample.Element == "MenuItem" && sample.Text == "Añadir a la cola" &&
                                            sample.IconSize == 18),
                "Unavailable actions use 18 px menu icons");

            var playlistActionText = menuVisuals.FirstOrDefault(node =>
                node.ParentText == "Añadir álbum a una playlist" &&
                (node.Type == nameof(TextBlock) || node.Type == "AccessText") &&
                node.Text == "Añadir álbum a una playlist");
            var trailingSubmenuGlyph = menuVisuals.FirstOrDefault(node =>
                node.ParentText == "Añadir álbum a una playlist" &&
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
            Check(!contextMenu.IsOpen, "Escape closes the album context menu");
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Escape leaves the user on the album gallery");
            Check(fixture.ViewModel.Library.SelectedCollection == null,
                "Opening and dismissing an album menu does not open an album collection");
            Check(fixture.AlbumPlaylistWrites.Count == 0, "Dismissing the menu does not send an album playlist write");

            Click(window, card);
            var reopenedMenu = card.ContextMenu;
            Check(reopenedMenu is { IsOpen: true }, "The album menu can be reopened for the supported action");
            var addToPlaylist = Flatten(reopenedMenu!.Items)
                .Single(item => MenuHeaderText(item) == "Añadir álbum a una playlist");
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

            var submenuSamples = CaptureMenuStyles(reopenedMenu, Flatten(reopenedMenu.Items).ToArray());
            var submenuVisuals = CaptureMenuVisuals(Flatten(reopenedMenu.Items).ToArray());
            var submenuSurface = CaptureSubmenuSurface(addToPlaylist);
            var submenuDiagnosticsPath = Path.Combine(directory, "album-playlist-submenu-diagnostics.json");
            File.WriteAllText(submenuDiagnosticsPath, JsonSerializer.Serialize(
                new { Styles = submenuSamples, Visuals = submenuVisuals, Surface = submenuSurface },
                new JsonSerializerOptions { WriteIndented = true }));
            CaptureTopLevel(TopLevel.GetTopLevel(playlistItem) ?? window, directory, "album-playlist-submenu-popup");
            Check(submenuSurface.Background == "#1E1E21",
                $"Playlist submenu surface background is {submenuSurface.Background ?? "unset"}; expected #1E1E21");
            CheckMenuStyle(submenuSamples, "MenuItem", playlist.Name, foreground: "#DEDFD9", background: "#18181B",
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
            Check(!reopenedMenu.IsOpen, "A second Escape closes the album menu");
            Check(fixture.AlbumPlaylistWrites.Count == 0,
                "Dismissing both menu levels does not send an album playlist write");

            Click(window, card);
            reopenedMenu = card.ContextMenu;
            addToPlaylist = Flatten(reopenedMenu!.Items)
                .Single(item => MenuHeaderText(item) == "Añadir álbum a una playlist");
            playlistItem = addToPlaylist.Items.OfType<MenuItem>().Single(item => MenuHeaderText(item) == playlist.Name);
            Click(window, addToPlaylist);
            Wait(window, () => addToPlaylist.IsSubMenuOpen && playlistItem.IsEffectivelyVisible);
            Click(window, playlistItem);
            Wait(window, () => fixture.AlbumPlaylistWrites.Count == 1 && !fixture.ViewModel.IsLoading);
            Check(fixture.AlbumPlaylistWrites.Single() == new AlbumPlaylistWrite(playlist.Id, album.Id),
                "Adding an album calls the fixture's playlist-album endpoint with the selected IDs");
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage,
                "Adding an album to a playlist leaves the album gallery open");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Console.WriteLine(
                "PASS: Album actions open on click, dismiss on Escape, and use the fixture playlist endpoint.");
        }

        private static IEnumerable<MenuItem> Flatten(IEnumerable items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                yield return item;

                foreach (var nested in Flatten(item.Items))
                    yield return nested;
            }
        }

        private static string? MenuHeaderText(MenuItem item) => item.Header switch
        {
            string text => text,
            TextBlock block => block.Text,
            Control control => control.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text,
            _ => null
        };

        private static List<MenuStyleSample> CaptureMenuStyles(ContextMenu menu, IEnumerable<MenuItem> items)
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
                var iconKind = item.Icon is MusifyIcon icon ? icon.Kind : null;
                samples.Add(new MenuStyleSample("MenuItem", text, null,
                    textBlock == null ? null : ColorOf(textBlock.Foreground),
                    presenter == null ? null : ColorOf(presenter.Foreground),
                    rowBorder == null ? null : ColorOf(rowBorder.Background),
                    EffectiveOpacity(item), textBlock?.FontSize ?? 0,
                    item.Bounds.Height, item.Bounds.Width, iconKind,
                    item.Icon is MusifyIcon menuIcon ? menuIcon.Size : null,
                    textBlock?.TextTrimming.ToString()));
            }

            return samples;
        }

        private static List<MenuVisualSample> CaptureMenuVisuals(IEnumerable<MenuItem> items)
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

        private static void WriteFocusDiagnostics(Window window, ContextMenu menu, IEnumerable<MenuItem> items,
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

        private static SubmenuSurfaceSample CaptureSubmenuSurface(MenuItem menuItem)
        {
            var popup = menuItem.GetVisualDescendants().OfType<Popup>().FirstOrDefault(item => item.IsOpen);
            var child = popup?.Child as Control;
            var border = child?.GetVisualDescendants().OfType<Border>().FirstOrDefault();
            return new SubmenuSurfaceSample(popup?.GetType().Name, child?.GetType().Name, border?.Name,
                border == null ? null : ColorOf(border.Background), border?.Bounds.Size.ToString());
        }

        private static void CheckMenuStyle(IReadOnlyCollection<MenuStyleSample> samples, string element, string? text,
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

        private static double EffectiveOpacity(Control control) =>
            control.GetVisualAncestors()
                .OfType<Control>()
                .Append(control)
                .Aggregate(1d, (value, ancestor) => value * ancestor.Opacity);

        private static string? ColorOf(IBrush? brush) => brush switch
        {
            SolidColorBrush solid when solid.Color.A == byte.MaxValue =>
                $"#{solid.Color.R:X2}{solid.Color.G:X2}{solid.Color.B:X2}",
            SolidColorBrush solid => solid.Color.ToString(),
            null => null,
            _ => brush.ToString()
        };

        private static void Click(Window window, Control control)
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

        private static void MovePointer(Window window, Control control)
        {
            var topLevel = TopLevel.GetTopLevel(control) ?? window;
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                topLevel)!.Value;
            topLevel.MouseMove(point, RawInputModifiers.None);
            VisualHarness.Pump(window);
        }

        private static void CaptureTopLevel(TopLevel topLevel, string directory, string name)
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
            throw new InvalidOperationException("Album context fixture did not finish loading.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
