using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Library;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.VisualTests.Pages.Library
{
    static class CollectionAuditChecks
    {
        public static void Run(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync(null).CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.SelectedCollection != null);

            var page = (CollectionDetailPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var title = page.FindControl<TextBlock>("TitleDisplay")!;
            DoubleClick(window, title);
            var titleEditor = page.FindControl<TextBox>("TitleEditor")!;
            Check(titleEditor.IsVisible, "Pointer double-click opens the owned playlist title editor");
            PageInteractionChecks.Click(window, titleEditor);
            titleEditor.SelectAll();
            window.KeyTextInput("Unsaved title");
            VisualHarness.Pump(window);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            VisualHarness.Pump(window);
            Check(!titleEditor.IsVisible && title.Text == "Hola", "Escape cancels the title draft");

            title.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            VisualHarness.Pump(window);
            Check(titleEditor.IsVisible, "Space opens the owned playlist title editor");
            PageInteractionChecks.Click(window, titleEditor);
            titleEditor.SelectAll();
            window.KeyTextInput("Rejected title");
            VisualHarness.Pump(window);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            VisualHarness.Pump(window);
            Wait(window, () => fixture.ViewModel.Shell.HasError && titleEditor.IsVisible);
            Check(titleEditor.Text == "Rejected title", "A failed metadata request keeps its draft in the editor");

            fixture.AllowPlaylistWrites();
            PageInteractionChecks.Click(window, titleEditor);
            titleEditor.SelectAll();
            window.KeyTextInput("Saved audit title");
            VisualHarness.Pump(window);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading
                              && fixture.ViewModel.Library.SelectedCollection?.Title == "Saved audit title");
            Check(!fixture.ViewModel.Shell.HasError, "A successful retry saves and closes the title editor");

            page = (CollectionDetailPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var description = page.FindControl<TextBlock>("CollectionDescription")!;
            description.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            VisualHarness.Pump(window);
            var descriptionEditor = page.FindControl<TextBox>("DescriptionEditor")!;
            Check(descriptionEditor.IsVisible, "Enter opens the owned playlist description editor");
            PageInteractionChecks.Click(window, descriptionEditor);
            descriptionEditor.SelectAll();
            window.KeyTextInput("Saved audit description");
            VisualHarness.Pump(window);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            VisualHarness.Pump(window);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading
                              && fixture.ViewModel.Library.SelectedCollection?.Subtitle == "Saved audit description");

            page = (CollectionDetailPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            VisualHarness.Capture(window, directory, "playlist-inline-saved");

            var search = page.FindControl<TextBox>("TrackSearch")!;
            PageInteractionChecks.Click(window, search);
            window.KeyTextInput("Hello");
            VisualHarness.Pump(window);
            var detail = (CollectionDetailViewModel)page.DataContext!;
            Wait(window, () => detail.DisplayedTracks.Count == 1);
            Check(detail.DisplayedTracks[0].Title == "Hello", "Playlist search filters tracks from typed input");

            PageInteractionChecks.Navigate(window, view, 1360, "Library");
            var library = (LibraryPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var playlistCard = library.GetVisualDescendants().OfType<Button>()
                .First(button => button.Classes.Contains("library-gallery-card"));
            PageInteractionChecks.Click(window, playlistCard);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading
                              && view.FindControl<ContentControl>("PageHost")!.Content is CollectionDetailPage);

            page = (CollectionDetailPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var delete = page.FindControl<Button>("DeleteCollectionButton")!;
            PageInteractionChecks.Click(window, delete);
            var confirmation = page.FindControl<ConfirmationPanel>("PlaylistDeletion")!;
            Check(confirmation.IsOpen, "Pointer opens playlist deletion confirmation");
            PageInteractionChecks.Click(window, confirmation.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Content as string == UiText.Cancel));
            Check(!confirmation.IsOpen && fixture.ViewModel.Library.Playlists.Count > 0,
                "Pointer cancels playlist deletion without changing the library");

            PageInteractionChecks.Navigate(window, view, 1360, "Library");
            library = (LibraryPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            PageInteractionChecks.Click(window, library.FindControl<Button>("CreateAction")!);
            var dialog = view.FindControl<ContentControl>("DialogHost")!;
            Check(dialog.IsVisible, "Pointer opens playlist creation dialog");
            PageInteractionChecks.Click(window, dialog.GetVisualDescendants().OfType<Button>()
                .Single(button => button.IsEffectivelyVisible && button.Content as string == UiText.Cancel));
            Check(!dialog.IsVisible, "Pointer cancels playlist creation dialog");

            window.Close();
            view.DisposeAsync().CompleteSynchronously();
            Console.WriteLine(
                "PASS: Collection metadata editing, failed-save recovery, track filtering, and playlist dialog confirmations.");
        }

        static void Wait(Window window, Func<bool> condition)
        {
            var started = Environment.TickCount64;
            while (!condition() && Environment.TickCount64 - started < 5000)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(5);
            }

            Check(condition(), "Collection audit operation completes in time");
        }

        static void DoubleClick(Window window, Control control)
        {
            control.BringIntoView();
            VisualHarness.Pump(window);
            var point = control.TranslatePoint(
                new Point(Math.Min(20, control.Bounds.Width / 2), control.Bounds.Height / 2),
                window)!.Value;
            for (var click = 0; click < 2; click++)
            {
                window.MouseMove(point, RawInputModifiers.None);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                VisualHarness.Pump(window);
            }
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
