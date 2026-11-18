using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Core.Models.Tracks;
using Native.Core.ViewModels;
using Native.Features.Editors;
using Native.Features.Music;

namespace Native.VisualTests.Features.Music
{
    internal static class MusicGeometryChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 1360, 1025, 1920 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new Window { Width = width, Height = 844, Content = view };
                window.Show();
                VisualHarness.Pump(window);
                Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);
                VisualHarness.Navigate(view, width, "Music");

                var customTracks = Enumerable.Range(1, 12)
                    .Select(index => new TrackViewModel(
                        new Track(
                            Guid.NewGuid(),
                            index == 12 ? new string('L', 200) : $"Geometry fixture song {index}",
                            "A Fixture Artist", "Completed", 241, 0, DateTime.UtcNow, DateTime.UtcNow, "layout-sample",
                            ["Alternative rock", "Dream pop", "Electronic", "Indie", "Latin urban", "Synthpop"],
                            IsExplicit: false),
                        _ => Task.CompletedTask,
                        _ => Task.CompletedTask,
                        isLiked: false,
                        coverUrl: null,
                        queueEntryId: null,
                        selectQueueEntry: null,
                        canSelectQueueEntry: null))
                    .ToArray();
                foreach (var track in customTracks)
                    fixture.ViewModel.Library.MyTracks.Add(track);
                VisualHarness.Pump(window);

                var page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                var library = page.FindControl<Border>("DesktopTrackLibrary")!;
                var contentWidth = library.Bounds.Width - 48;
                var wide = contentWidth >= 1100;
                Check(page.FindControl<Grid>("MusicWideHeader")!.IsVisible == wide,
                    $"{width}px music switches to wide headings at the shared content-width threshold");

                var custom = customTracks[^1];
                var scroll = page.FindControl<ScrollViewer>("DesktopTracksScroll")!;
                var wheelPoint = scroll.TranslatePoint(
                    new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                    window)!.Value;
                for (var attempt = 0;
                     attempt < 40 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                     attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(0, -480), RawInputModifiers.None);
                    VisualHarness.Pump(window);
                }

                Check(scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1,
                    $"{width}px pointer wheel reaches the final song in the long list");

                var row = page.GetVisualDescendants().OfType<Grid>()
                    .Single(grid => grid.Name == "MusicTrackRow"
                                    && grid.DataContext is TrackViewModel track && track.Id == custom.Id);
                var summaryName = wide ? "MusicTrackWideSummary" : "MusicTrackSummary";
                var summary = row.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == summaryName);
                Check(summary.IsEffectivelyVisible, $"{width}px row uses the correct layout for its content width");
                CheckCellsDoNotOverlap(summary, $"{width}px song row cells do not overlap");

                var edit = row.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled &&
                        Avalonia.Automation.AutomationProperties.GetName(button) == "Edit song");
                PageInteractionChecks.Click(window, edit);
                var editor = page.GetVisualDescendants().OfType<TrackEditorPage>()
                    .Single(control => control.IsEffectivelyVisible);
                var editorGrid = editor.FindControl<Grid>("InlineEditorGrid")!;
                Check(editorGrid.ColumnDefinitions.Count == (wide ? 8 : 6),
                    $"{width}px inline editor follows the active table layout");

                var title = editor.FindControl<TextBox>("InlineTitleInput")!;
                PageInteractionChecks.Click(window, title);
                title.SelectAll();
                window.KeyTextInput("Unsaved geometry draft");
                VisualHarness.Pump(window);
                Check(title.Text == "Unsaved geometry draft", $"{width}px inline editor accepts an unsaved title");

                var cancel = editor.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.Content as string == "Cancel" && button.IsEffectivelyVisible);
                PageInteractionChecks.Click(window, cancel);
                VisualHarness.Pump(window);

                page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                row = page.GetVisualDescendants().OfType<Grid>()
                    .Single(grid => grid.Name == "MusicTrackRow"
                                    && grid.DataContext is TrackViewModel track && track.Id == custom.Id);
                scroll = page.FindControl<ScrollViewer>("DesktopTracksScroll")!;
                Check(!view.GetVisualDescendants().OfType<TrackEditorPage>().Any(control => control.IsEffectivelyVisible) &&
                      page.InlineEditor == null && row.IsEffectivelyVisible && custom.Title == new string('L', 200),
                    $"{width}px cancellation discards the unsaved title and restores its row");

                if (wide)
                    CheckWideRowPlayback(window, page, fixture.ViewModel, scroll);
                else
                    CheckCompactRowPlayback(window, page, fixture.ViewModel, scroll);

                VisualHarness.Capture(window, directory, $"native-music-geometry-{width}x844");
                window.Close();
                view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }

        private static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (ready())
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - started < 5000);
            throw new TimeoutException("Music geometry fixture did not become ready.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void CheckCellsDoNotOverlap(Grid summary, string message)
        {
            var cells = summary.Children.OfType<Control>()
                .Where(control => control.IsVisible && control.Bounds.Width > 0 && !control.Classes.Contains("row-hover"))
                .Select(control => (Control: control, Position: control.TranslatePoint(default, summary)!.Value))
                .OrderBy(cell => cell.Position.X)
                .ToArray();
            for (var index = 1; index < cells.Length; index++)
            {
                var priorRight = cells[index - 1].Position.X + cells[index - 1].Control.Bounds.Width;
                Check(cells[index].Position.X >= priorRight - 1, message);
            }
        }

        private static void CheckWideRowPlayback(Window window, MusicPage page, MusifyViewModel viewModel,
            ScrollViewer scroll)
        {
            var wheelPoint = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0; attempt < 40 && scroll.Offset.Y > 1; attempt++)
            {
                window.MouseWheel(wheelPoint, new Vector(0, 480), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            var track = viewModel.Library.MyTracks[0];
            var row = FindWideSummary(page, track.Id);
            var title = row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == track.Title);
            PageInteractionChecks.Click(window, title);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            Check(viewModel.Player.CurrentTrack?.Id == track.Id,
                "Wide song title pointer playback uses the fixture player");

            var secondTrack = viewModel.Library.MyTracks[1];
            var secondRow = FindWideSummary(page, secondTrack.Id);
            secondRow.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == secondTrack.Id);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id, "Wide song row Enter playback uses keyboard input");

            var delete = row.GetVisualDescendants().OfType<Button>()
                .Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Delete song");
            PageInteractionChecks.Click(window, delete);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id,
                "Clicking the disabled delete action does not play the song row");

            PageInteractionChecks.Click(window, title);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            secondRow.Focus();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == secondTrack.Id);
            Check(viewModel.Player.CurrentTrack?.Id == secondTrack.Id, "Wide song row Space playback uses keyboard input");
        }

        private static Grid FindWideSummary(MusicPage page, Guid trackId) => page.GetVisualDescendants().OfType<Grid>()
            .Single(grid => grid.Name == "MusicTrackWideSummary"
                            && grid.DataContext is TrackViewModel item && item.Id == trackId);

        private static void CheckCompactRowPlayback(Window window, MusicPage page, MusifyViewModel viewModel,
            ScrollViewer scroll)
        {
            var wheelPoint = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0; attempt < 40 && scroll.Offset.Y > 1; attempt++)
            {
                window.MouseWheel(wheelPoint, new Vector(0, 480), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            var track = viewModel.Library.MyTracks[0];
            var row = page.GetVisualDescendants().OfType<Grid>()
                .Single(grid => grid.Name == "MusicTrackSummary"
                                && grid.DataContext is TrackViewModel item && item.Id == track.Id);
            var status = row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "StatusText");
            PageInteractionChecks.Click(window, status);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            Check(viewModel.Player.CurrentTrack?.Id == track.Id,
                "Compact row metadata pointer playback uses the fixture player");
        }
    }
}
