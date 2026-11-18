using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Core.Models.Uploads;
using Native.Core.ViewModels;
using Native.Features.Albums;
using Native.Features.Editors;
using Native.Features.Library;
using Native.Features.Music;

namespace Native.VisualTests.Features.Editors
{
    internal static class EditorAuditChecks
    {
        public static void Run(string directory)
        {
            VerifyPlaylistAtShortDesktopHeight();
            VerifyPlaylistCreation();
            VerifyAlbumFitsNarrowDesktop();
            VerifyTrackEditorStateAcrossResponsiveModes(directory);
            VerifyUploadDraftEditorCanBeCancelled();
            VerifyMobileAlbumSongSelectionNavigation();
            Console.WriteLine("PASS: Editor responsive layouts, typed edits, mode changes, and cancellation.");
        }

        private static void VerifyPlaylistCreation()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.Playlists.Count > 0);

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
            Wait(window, () => fixture.ViewModel.HasError && !fixture.ViewModel.IsBusy);
            Check(dialog.IsVisible && name.Text == "Created fixture playlist",
                "A failed playlist creation keeps the typed draft");

            fixture.AllowPlaylistWrites();
            Click(window, editor.FindControl<Button>("SaveButton")!);
            Wait(window, () => !dialog.IsVisible && !fixture.ViewModel.IsBusy);
            Check(fixture.ViewModel.Library.Playlists.Any(playlist => playlist.Title == "Created fixture playlist")
                  && !fixture.ViewModel.HasError,
                "Successful fixture playlist creation closes the dialog and refreshes the library");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void VerifyPlaylistAtShortDesktopHeight()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1025, Height = 560, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            fixture.ViewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
            VisualHarness.Pump(window);

            var editor = (PlaylistEditorPage)view.FindControl<ContentControl>("DialogHost")!.Content!;
            Check(editor.FindControl<Button>("ChooseCoverButton")!.Width == 120,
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
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void VerifyAlbumFitsNarrowDesktop()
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
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void VerifyTrackEditorStateAcrossResponsiveModes(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, 1360, "Music");
            var music = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var edit = music.GetVisualDescendants().OfType<Button>()
                .First(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Edit song"
                                 && button.IsEffectivelyVisible);
            Click(window, edit);
            var host = music.GetVisualDescendants().OfType<ContentControl>()
                .First(control => control.Name == "InlineEditorHost" && control.IsVisible);
            var editor = (TrackEditorPage)host.Content!;

            var title = new string('T', 200);
            var inlineTitle = editor.FindControl<TextBox>("InlineTitleInput")!;
            Click(window, inlineTitle);
            inlineTitle.SelectAll();
            window.KeyTextInput(title);
            VisualHarness.Pump(window);
            Check(inlineTitle.Text == title, "The inline title accepts pointer-focused typing up to 200 characters");
            VisualHarness.Capture(window, directory, "inline-editor-1360");

            var save = editor.FindControl<Button>("InlineSaveButton")!;
            Wait(window, () => save.IsEnabled);
            Click(window, save);
            Wait(window, () => save.Content as string == "Save"
                               && editor.FindControl<TextBlock>("InlineValidationMessage")!.IsVisible);
            Check(host.IsVisible && editor.FindControl<TextBlock>("InlineValidationMessage")!.IsVisible,
                "A failed save keeps the inline editor open and displays its error");

            window.Width = 390;
            VisualHarness.Pump(window);
            var mobileEditor = (TrackEditorPage)view.FindControl<ContentControl>("TrackEditorHost")!.Content!;
            var mobileTitle = mobileEditor.FindControl<TextBox>("MobileTitleInput")!;
            Check(mobileTitle.Text == title, "Resizing to phone width preserves the unsaved title");

            window.Width = 1360;
            VisualHarness.Pump(window);
            var restoredHost = music.GetVisualDescendants().OfType<ContentControl>()
                .First(control => control.Name == "InlineEditorHost" && control.IsVisible);
            Check(((TrackEditorPage)restoredHost.Content!).FindControl<TextBox>("InlineTitleInput")!.Text == title,
                "Resizing back to desktop preserves the unsaved title in the inline editor");

            var cancel = restoredHost.GetVisualDescendants().OfType<Button>()
                .First(button => button.Content as string == "Cancel" && button.IsEffectivelyVisible);
            Click(window, cancel);
            Check(!restoredHost.IsVisible && fixture.ViewModel.Library.MyTracks[0].Title != title,
                "Pointer cancellation discards the unsaved title and restores the song row");

            fixture.AllowTrackUpdates();
            var reopenedEdit = view.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible
                                 && Avalonia.Automation.AutomationProperties.GetName(button) == "Edit song");
            Click(window, reopenedEdit);
            var successEditor = view.GetVisualDescendants().OfType<TrackEditorPage>()
                .Single(control => control.IsEffectivelyVisible);
            var successTitle = successEditor.FindControl<TextBox>("InlineTitleInput")!;
            Click(window, successTitle);
            successTitle.SelectAll();
            window.KeyTextInput("Saved fixture song");
            VisualHarness.Pump(window);

            music = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var filter = music.FindControl<TextBox>("SongSearch")!;
            Click(window, filter);
            window.KeyTextInput("Space");
            VisualHarness.Pump(window);
            Click(window, filter);
            filter.SelectAll();
            window.KeyTextInput(string.Empty);
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            VisualHarness.Pump(window);
            Check(ReferenceEquals(music.InlineEditor, successEditor) && successTitle.Text == "Saved fixture song",
                "Filtering away and restoring an edited row preserves its draft");

            Click(window, successEditor.FindControl<Button>("InlineSaveButton")!);
            Wait(window, () => !fixture.ViewModel.IsBusy
                               && !view.GetVisualDescendants().OfType<TrackEditorPage>()
                                   .Any(control => control.IsEffectivelyVisible));
            Check(fixture.ViewModel.Library.MyTracks.Any(track => track.Title == "Saved fixture song")
                  && !fixture.ViewModel.HasError,
                "A successful fixture save refreshes the song row and closes its inline editor");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void VerifyUploadDraftEditorCanBeCancelled()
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

            var open = page.GetVisualDescendants().OfType<Button>()
                .First(button => button.Tag == drafts[0] && button.Classes.Contains("draft-mobile-main"));
            Click(window, open);
            VisualHarness.Pump(window);
            Check(page.IsEditorOpen, "Pointer opens upload details for the selected draft");

            var title = page.FindControl<TextBox>("EditorTitle")!;
            Click(window, title);
            title.SelectAll();
            window.KeyTextInput("Long revised song title");
            VisualHarness.Pump(window);
            Check(title.Text == "Long revised song title", "The upload editor accepts typed title changes");
            Click(window, page.GetVisualDescendants().OfType<Button>()
                .First(button => button.Content as string == "Save changes"));
            VisualHarness.Pump(window);
            Check(!page.IsEditorOpen && drafts[0].Title == "Long revised song title",
                "Saving upload details keeps metadata as a local draft change");

            var secondOpen = page.GetVisualDescendants().OfType<Button>()
                .First(button => button.Tag == drafts[1] && button.Classes.Contains("draft-mobile-main"));
            Click(window, secondOpen);
            VisualHarness.Pump(window);
            var secondTitle = page.FindControl<TextBox>("EditorTitle")!;
            Click(window, secondTitle);
            secondTitle.SelectAll();
            window.KeyTextInput("Discard this title");
            VisualHarness.Pump(window);
            Click(window, page.FindControl<Grid>("MobileEditorHeading")!.GetVisualDescendants().OfType<Button>().First());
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

            var finalOpen = page.GetVisualDescendants().OfType<Button>()
                .First(button => button.Tag == drafts[^1] && button.Classes.Contains("draft-mobile-main"));
            var finalPoint = finalOpen.TranslatePoint(
                new Point(finalOpen.Bounds.Width / 2, finalOpen.Bounds.Height / 2),
                scroll)!.Value;
            Check(finalPoint.Y >= 0 && finalPoint.Y <= scroll.Viewport.Height,
                "The final upload draft remains reachable by pointer wheel");
            Click(window, finalOpen);
            Check(page.IsEditorOpen && page.FindControl<TextBox>("EditorTitle")!.Text == "Unreleased song 12",
                "Pointer opens the final upload draft");

            Click(window, page.FindControl<Grid>("MobileEditorHeading")!.GetVisualDescendants().OfType<Button>().First());
            Click(window, page.FindControl<Grid>("MobileReviewHeading")!.GetVisualDescendants().OfType<Button>().Single());
            Check(view.FindControl<ContentControl>("PageHost")!.Content is MusicPage,
                "Upload review back returns to Music");

            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void VerifyMobileAlbumSongSelectionNavigation()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, 390, "Albums");
            var page = (AlbumsPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            Click(window, page.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.Content as string == "Create album"));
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
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        private static void Click(Window window, Control control)
        {
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            VisualHarness.Pump(window);
        }

        private static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            Check(condition(), "Editor fixture loaded in time");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
