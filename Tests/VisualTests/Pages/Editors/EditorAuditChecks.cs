using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Pages.Albums;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Music;

namespace Musify.Native.VisualTests.Pages.Editors
{
    static class EditorAuditChecks
    {
        public static void Run(string directory)
        {
            VerifyPlaylistAtShortDesktopHeight();
            VerifyPlaylistCreation();
            VerifyMobilePlaylistEditorMatchesAlbumEditor(directory);
            VerifyAlbumFitsNarrowDesktop();
            VerifyTrackEditorStateAcrossResponsiveModes(directory);
            VerifyUploadDraftEditorCanBeCancelled();
            VerifyMobileAlbumSongSelectionNavigation();
            Console.WriteLine("PASS: Editor responsive layouts, typed edits, mode changes, and cancellation.");
        }

        static void VerifyPlaylistCreation()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);

            PageInteractionChecks.Navigate(window, view, 1360, "Library");
            var library = (LibraryPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            Click(window, library.FindControl<Button>("CreateAction")!);
            var dialog = view.FindControl<ContentControl>("DialogHost")!;
            var editor = (PlaylistEditorPage)dialog.Content!;
            Click(window, editor.FindControl<Button>("SaveButton")!);
            Check(editor.FindControl<TextBlock>("ValidationMessage")!.IsVisible && dialog.IsVisible,
                "Blank playlist validation keeps the dialog open");

            var name = editor.FindControl<TextBox>("NameInput")!;
            Click(window, name);
            window.KeyTextInput("Created fixture playlist");
            VisualHarness.Pump(window);
            Click(window, editor.FindControl<Button>("SaveButton")!);
            Wait(window, () => fixture.ViewModel.Shell.HasError && !fixture.ViewModel.Shell.IsLoading);
            Check(dialog.IsVisible && name.Text == "Created fixture playlist",
                "A failed playlist creation keeps the typed draft");

            fixture.AllowPlaylistWrites();
            Click(window, editor.FindControl<Button>("SaveButton")!);
            Wait(window, () => !dialog.IsVisible && !fixture.ViewModel.Shell.IsLoading);
            Check(fixture.ViewModel.Library.Playlists.Any(playlist => playlist.Title == "Created fixture playlist")
                  && !fixture.ViewModel.Shell.HasError,
                "Successful fixture playlist creation closes the dialog and refreshes the library");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyMobilePlaylistEditorMatchesAlbumEditor(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);

            PageInteractionChecks.Navigate(window, view, 390, "Library");
            var library = (LibraryPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            view.TryFindResource("Musify.Brush.Background.Surface", view.ActualThemeVariant, out var surface);
            view.TryFindResource("Musify.Brush.Background.Base", view.ActualThemeVariant, out var pageBackground);
            var shortcuts = library.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("library-shortcut")).ToArray();
            Check(shortcuts.Length == 4 && shortcuts.All(button => Equals(button.Background, surface)),
                "Mobile library shortcuts use the surface color");

            Click(window, library.FindControl<Button>("MobileCreate")!);
            VisualHarness.Pump(window);
            var editor = (PlaylistEditorPage)view.FindControl<ContentControl>("DialogHost")!.Content!;
            Check(Equals(editor.FindControl<Grid>("EditorBackdrop")!.Background, pageBackground),
                "The mobile playlist editor covers the page without a modal backdrop");

            var labels = editor.GetVisualDescendants().OfType<TextBlock>()
                .Where(label => label.Classes.Contains("playlist-label")).Select(label => label.Text).ToArray();
            Check(labels.SequenceEqual(new[] { UiText.PlaylistName, UiText.Description }),
                "The mobile playlist editor uses the album editor label casing");

            var publicSwitch = editor.GetVisualDescendants().OfType<ToggleButton>()
                .Single(toggle => toggle.Classes.Contains("playlist-public"));
            Check(!publicSwitch.IsEffectivelyVisible,
                "Creating a playlist on mobile only asks for the cover, name and description");

            fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
            fixture.ViewModel.Library.Editor.EditPlaylistCommand.Execute(fixture.ViewModel.Library.Playlists[0]);
            VisualHarness.Pump(window);
            var existing = (PlaylistEditorPage)view.FindControl<ContentControl>("DialogHost")!.Content!;
            Check(existing.GetVisualDescendants().OfType<ToggleButton>()
                    .Single(toggle => toggle.Classes.Contains("playlist-public")).IsEffectivelyVisible,
                "Editing a playlist on mobile keeps the public switch");
            VisualHarness.Capture(window, directory, "native-playlist-edit-390");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyPlaylistAtShortDesktopHeight()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1025, Height = 560, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            fixture.ViewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
            VisualHarness.Pump(window);

            var editor = (PlaylistEditorPage)view.FindControl<ContentControl>("DialogHost")!.Content!;
            Check(editor.FindControl<Button>("ChooseCoverButton")!.Width == 144,
                "The playlist editor stacks its cover and fields at short desktop heights");

            var name = editor.FindControl<TextBox>("NameInput")!;
            Click(window, name);
            window.KeyTextInput("A long playlist title that remains editable");
            VisualHarness.Pump(window);
            Check(name.Text == "A long playlist title that remains editable",
                "The compact playlist name accepts pointer-focused typing");

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            VisualHarness.Pump(window);
            Check(!view.FindControl<ContentControl>("DialogHost")!.IsVisible,
                "Escape closes the playlist editor at a short window height");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyAlbumFitsNarrowDesktop()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1100, Height = 560, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            fixture.ViewModel.Library.Editor.CreateAlbumCommand.Execute(null);
            VisualHarness.Pump(window);

            var page = (AlbumEditorPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var panels = page.FindControl<Grid>("AlbumPanelGrid")!;
            Check(panels.MinWidth <= 0, "Narrow desktop album panels do not impose a 900px minimum width");
            Check(panels.Bounds.Width <= page.FindControl<ScrollViewer>("AlbumPanelsScroll")!.Viewport.Width + 1,
                "Narrow desktop album panels fit the available viewport");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyTrackEditorStateAcrossResponsiveModes(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, 1360, "Music");
            var music = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var edit = music.GetVisualDescendants().OfType<Button>()
                .First(button => Avalonia.Automation.AutomationProperties.GetName(button) == UiText.EditSong
                                 && button.IsEffectivelyVisible);
            Click(window, edit);
            var host = view.FindControl<ContentControl>("TrackEditorHost")!;
            var editor = (TrackEditorPage)host.Content!;

            var title = new string('T', 200);
            var inlineTitle = editor.FindControl<TextBox>("SongTitleInput")!;
            Click(window, inlineTitle);
            inlineTitle.SelectAll();
            window.KeyTextInput(title);
            VisualHarness.Pump(window);
            Check(inlineTitle.Text == title, "The song title accepts pointer-focused typing up to 200 characters");
            VisualHarness.Capture(window, directory, "song-dialog-1360");

            var save = editor.FindControl<Button>("SongSaveButton")!;
            Wait(window, () => save.IsEnabled);
            Click(window, save);
            Wait(window, () => editor.FindControl<TextBlock>("SongValidationMessage")!.IsVisible);
            Check(host.IsVisible && editor.FindControl<TextBlock>("SongValidationMessage")!.IsVisible,
                "A failed save keeps the song dialog open and displays its error");

            window.Width = 390;
            VisualHarness.Pump(window);
            var mobileEditor = (TrackEditorPage)view.FindControl<ContentControl>("TrackEditorHost")!.Content!;
            var mobileTitle = mobileEditor.FindControl<TextBox>("SongTitleInput")!;
            Check(mobileTitle.Text == title, "Resizing to phone width preserves the unsaved title");

            window.Width = 1360;
            VisualHarness.Pump(window);
            var restoredHost = host;
            Check(((TrackEditorPage)restoredHost.Content!).FindControl<TextBox>("SongTitleInput")!.Text == title,
                "Resizing back to desktop preserves the unsaved title in the song dialog");

            var cancel = restoredHost.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "DesktopCancelButton");
            Click(window, cancel);
            Check(!restoredHost.IsVisible && fixture.ViewModel.Library.MyTracks[0].Title != title,
                "Pointer cancellation discards the unsaved title and restores the song row");

            fixture.AllowTrackUpdates();
            var reopenedEdit = view.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible
                                 && Avalonia.Automation.AutomationProperties.GetName(button) == UiText.EditSong);
            Click(window, reopenedEdit);
            var successEditor = view.GetVisualDescendants().OfType<TrackEditorPage>()
                .Single(control => control.IsEffectivelyVisible);
            var successTitle = successEditor.FindControl<TextBox>("SongTitleInput")!;
            Click(window, successTitle);
            successTitle.SelectAll();
            window.KeyTextInput("Saved fixture song");
            VisualHarness.Pump(window);

            Click(window, successEditor.FindControl<Button>("SongSaveButton")!);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading
                               && !view.GetVisualDescendants().OfType<TrackEditorPage>()
                                   .Any(control => control.IsEffectivelyVisible));
            Check(fixture.ViewModel.Library.MyTracks.Any(track => track.Title == "Saved fixture song")
                  && !fixture.ViewModel.Shell.HasError,
                "A successful fixture save refreshes the song row and closes its song dialog");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyUploadDraftEditorCanBeCancelled()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 560, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            fixture.ViewModel.Library.Editor.UploadCommand.Execute(null);
            VisualHarness.Pump(window);

            var page = (UploadPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var drafts = Enumerable.Range(1, 12)
                .Select(index => page.Batch!.Add(new UploadAsset(
                    index == 1 ? "A very long unreleased song title.mp3" : $"Unreleased song {index}.mp3",
                    "mp3",
                    "audio/mpeg",
                    3,
                    () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3])))))
                .ToArray();
            VisualHarness.Pump(window);
            Check(drafts.Length == 12 && page.Batch!.Drafts.Count == 12, "The upload review keeps a large set of drafts");

            var open = page.GetVisualDescendants().OfType<Grid>()
                .First(row => row.DataContext == drafts[0] && row.Classes.Contains("upload-row"));
            Click(window, open);
            VisualHarness.Pump(window);
            Check(page.IsEditorOpen, "Pointer opens upload details for the selected draft");

            var title = page.FindControl<TextBox>("EditorTitle")!;
            Click(window, title);
            title.SelectAll();
            window.KeyTextInput("Long revised song title");
            VisualHarness.Pump(window);
            Check(title.Text == "Long revised song title", "The upload editor accepts typed title changes");
            var save = view.GetVisualDescendants().OfType<Button>()
                .First(button => button.Content as string == UiText.SaveChanges);
            save.BringIntoView();
            VisualHarness.Pump(window);
            Click(window, save);
            VisualHarness.Pump(window);
            Check(!page.IsEditorOpen && drafts[0].Title == "Long revised song title",
                "Saving upload details keeps metadata as a local draft change");

            var secondOpen = page.GetVisualDescendants().OfType<Grid>()
                .First(row => row.DataContext == drafts[1] && row.Classes.Contains("upload-row"));
            Click(window, secondOpen);
            VisualHarness.Pump(window);
            var secondTitle = page.FindControl<TextBox>("EditorTitle")!;
            Click(window, secondTitle);
            secondTitle.SelectAll();
            window.KeyTextInput("Discard this title");
            VisualHarness.Pump(window);
            Click(window, view.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CompactCancelButton"));
            VisualHarness.Pump(window);
            Check(!page.IsEditorOpen && drafts[1].Title == "Unreleased song 2",
                "Cancelling upload details discards unsaved title edits");

            var scroll = page.FindControl<ScrollViewer>("ReviewScroll")!;
            var pointer = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0;
                 attempt < 20 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                 attempt++)
            {
                window.MouseWheel(pointer, new Vector(0, -480), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            var finalOpen = page.GetVisualDescendants().OfType<Grid>()
                .First(row => row.DataContext == drafts[^1] && row.Classes.Contains("upload-row"));
            var finalPoint = finalOpen.TranslatePoint(
                new Point(finalOpen.Bounds.Width / 2, finalOpen.Bounds.Height / 2),
                scroll)!.Value;
            Check(finalPoint.Y >= 0 && finalPoint.Y <= scroll.Viewport.Height,
                "The final upload draft remains reachable by pointer wheel");
            Click(window, finalOpen);
            Check(page.IsEditorOpen && page.FindControl<TextBox>("EditorTitle")!.Text == "Unreleased song 12",
                "Pointer opens the final upload draft");

            Click(window, view.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CompactCancelButton"));
            Click(window, page.FindControl<Grid>("MobileReviewHeading")!.GetVisualDescendants().OfType<Button>().Single());
            Check(view.FindControl<ContentControl>("PageHost")!.Content is MusicPage,
                "Upload review back returns to Music");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void VerifyMobileAlbumSongSelectionNavigation()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, 390, "Albums");
            var page = (AlbumsPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            Click(window, view.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.Content as string == UiText.CreateAlbum));
            var editor = (AlbumEditorPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var next = editor.FindControl<Button>("MobileSubmitButton")!;
            Click(window, next);
            Check(editor.FindControl<StackPanel>("MobileSongs")!.IsVisible,
                "The mobile album editor advances to song selection");

            var track = fixture.ViewModel.Library.MyTracks[0];
            var trackRow = editor.GetVisualDescendants().OfType<Grid>().First(grid => ReferenceEquals(grid.Tag, track));
            var selection = trackRow.GetVisualDescendants().OfType<CheckBox>().Single();
            Click(window, selection);
            Check(track.IsAlbumTrackSelected, "A mobile song can be selected for an album");

            Click(window, editor.FindControl<Button>("MobileBackButton")!);
            Check(editor.FindControl<StackPanel>("MobileDetails")!.IsVisible && track.IsAlbumTrackSelected,
                "Back returns to album details and keeps the song selection");
            Click(window, editor.FindControl<Button>("MobileSubmitButton")!);
            Check(editor.FindControl<StackPanel>("MobileSongs")!.IsVisible && track.IsAlbumTrackSelected,
                "Advancing again preserves the selected song");

            Click(window, editor.FindControl<Button>("MobileBackButton")!);
            Click(window, editor.FindControl<Button>("MobileCancelButton")!);
            Check(view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage && !track.IsAlbumTrackSelected,
                "Cancelling the album flow clears temporary song selection");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
        }

        static void Click(Window window, Control control)
        {
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            VisualHarness.Pump(window);
        }

        static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            Check(condition(), "Editor fixture loaded in time");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
