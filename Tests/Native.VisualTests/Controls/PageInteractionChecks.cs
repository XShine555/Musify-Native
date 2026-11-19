using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Core.Models.Shared;
using Native.Core.Services.Navigation;
using Native.Features.Albums;
using Native.Features.Collections;
using Native.Features.Editors;
using Native.Features.Favorites;
using Native.Features.Library;
using Native.Features.Music;
using Native.Features.Search;
using Native.Shared.Components;

namespace Native.VisualTests.Controls
{
    static class PageInteractionChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 390, 1025, 1360 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var height = width == 1025 ? 560 : 844;
                var window = new Window { Width = width, Height = height, Content = view };
                window.Show();
                Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);

                Navigate(window, view, width, "Music");
                Require((Page(view) as MusicPage) != null, "Music route");
                var edit = Buttons(Page(view)).First(button => AutomationProperties.GetName(button) == "Edit song");
                Click(window, edit);
                Require(
                    view.GetVisualDescendants().OfType<TrackEditorPage>().Any(editor => editor.IsEffectivelyVisible),
                    "Pointer opens the song editor");
                if (height == 560)
                    VisualHarness.Capture(window, directory, "native-editor-low-desktop");

                var songEditor = view.GetVisualDescendants()
                    .OfType<TrackEditorPage>()
                    .Single(editor => editor.IsEffectivelyVisible);
                Click(window, Buttons(songEditor).First(button => button.Content as string == "Cancel"));
                Require(
                    !view.GetVisualDescendants().OfType<TrackEditorPage>().Any(editor => editor.IsEffectivelyVisible)
                        && (Page(view) as MusicPage) != null,
                    "Pointer closes the song editor");

                Navigate(window, view, width, "Library");
                var playlistCard = Buttons(Page(view)).First(button => button.Classes.Contains("library-gallery-card"));
                Click(window, playlistCard);
                Wait(window, () => !fixture.ViewModel.IsBusy);
                Require((Page(view) as CollectionDetailPage) != null, "Pointer opens a playlist");

                Navigate(window, view, width, "Library");
                var library = Page(view);
                Click(
                    window,
                    Buttons(library).First(button => button.Name == (width > 1024 ? "CreateAction" : "MobileCreate")));
                var dialog = view.FindControl<ContentControl>("DialogHost")!;
                Require(dialog.IsVisible, "Pointer opens the playlist dialog");
                var name = ((PlaylistEditorPage)dialog.Content!).FindControl<TextBox>("NameInput")!;
                Click(window, name);
                window.KeyTextInput("Unsaved playlist");
                VisualHarness.Pump(window);
                Require(name.Text == "Unsaved playlist", "Playlist dialog accepts typed input");
                Click(window, Buttons(dialog).First(button => button.Content as string == "Cancel"));
                Require(!dialog.IsVisible && (Page(view) as LibraryPage) != null, "Cancel returns to the library");

                Navigate(window, view, width, "Albums");
                Click(window, Buttons(Page(view)).Single(button => width > 1024
                    ? button.Name == "DesktopCreateCard"
                    : button.Name == "MobileCreate" || button.Content as string == "Create album"));
                Require((Page(view) as AlbumEditorPage) != null, "Pointer opens the album editor");
                if (width > 1024)
                {
                    Click(
                        window,
                        Buttons(Page(view)).First(button => AutomationProperties.GetName(button) == "Add song to album"));
                    Require(
                        fixture.ViewModel.Library.MyTracks.Any(track => track.IsAlbumTrackSelected),
                        "Album song selection is reachable");
                    Click(
                        window,
                        Buttons(Page(view))
                            .First(button => AutomationProperties.GetName(button) == "Remove song from album"));
                    Require(
                        fixture.ViewModel.Library.MyTracks.All(track => !track.IsAlbumTrackSelected),
                        "Album song removal is reachable");
                }

                Click(window, Buttons(Page(view)).First(button => button.Content as string == "Cancel"));
                Require((Page(view) as AlbumsPage) != null, "Album cancel returns to albums");

                Navigate(window, view, width, "Music");
                Click(
                    window,
                    Buttons(Page(view)).First(button => width > 1024
                        ? button.Content as string == "Upload songs"
                        : AutomationProperties.GetName(button) == "Upload songs"));
                Require((Page(view) as UploadPage) != null, "Pointer opens upload");

                Navigate(window, view, width, "Favorites");
                Require((Page(view) as FavoritesPage) != null, "Favorites route remains reachable after editors");

                fixture.PrepareSearch();
                var search = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
                Click(window, search);
                window.KeyTextInput("midnight");
                Wait(window, () => (Page(view) as SearchPage) != null && !fixture.ViewModel.IsBusy);
                Click(window, Buttons(Page(view)).First(button => button.Name == "SongsCategory"));
                Require(
                    (Page(view) as SearchPage) != null && fixture.ViewModel.Search.Tracks.Count > 0,
                    "Search categories remain clickable");

                window.Close();
                view.DisposeAsync().CompleteSynchronously();
                Console.WriteLine($"PASS: Page navigation, pointer actions, editor cancellation and search at {width}x{height}.");
            }
        }

        static Control Page(MainView view) => (Control)view.FindControl<ContentControl>("PageHost")!.Content!;

        static IEnumerable<Button> Buttons(Control root) =>
            root.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled);

        internal static void Navigate(Window window, MainView view, int width, string destination)
        {
            if (width <= 1024 && (destination == "Music" || destination == "Favorites" || destination == "Albums"))
            {
                Click(
                    window,
                    Buttons(view.FindControl<BottomNavigation>("NavigationBar")!)
                        .Single(button => (button.Tag as NativeRoute?) == NativeRoute.Library));
                Click(
                    window,
                    Buttons(Page(view))
                        .Single(button => (button.Tag as NativeRoute?) == Enum.Parse<NativeRoute>(destination)));
            }
            else
            {
                Control navigation = width > 1024
                    ? view.FindControl<SideBar>("DesktopNavigation")!
                    : view.FindControl<BottomNavigation>("NavigationBar")!;
                Click(
                    window,
                    Buttons(navigation)
                        .Single(button => (button.Tag as NativeRoute?) == Enum.Parse<NativeRoute>(destination)));
            }

            VisualHarness.Pump(window);
        }

        internal static void Click(Window window, Control control)
        {
            control.BringIntoView();
            VisualHarness.Pump(window);
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            VisualHarness.Pump(window);
        }

        static void Wait(Window window, Func<bool> ready)
        {
            var start = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (ready())
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - start < 5000);

            throw new InvalidOperationException("Page interaction did not finish.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
