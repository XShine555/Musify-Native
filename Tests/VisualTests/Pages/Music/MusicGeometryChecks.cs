using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Music;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Music
{
    static class MusicGeometryChecks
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
                var customTracks = Enumerable.Range(1, 12)
                    .Select(index => new TrackViewModel(
                        new Track(
                            Guid.NewGuid(),
                            index == 12 ? new string('L', 200) : $"Geometry fixture song {index}",
                            "A Fixture Artist", TrackAudioStatus.Completed, 241, 0, TimeProvider.System.GetUtcNow().UtcDateTime, TimeProvider.System.GetUtcNow().UtcDateTime, "layout-sample",
                            ["Alternative rock", "Dream pop", "Electronic", "Indie", "Latin urban", "Synthpop"],
                            IsExplicit: false),
                        new InertViewModelActions(),
                        new TrackRowOptions(IsLiked: false, CoverUrl: null, QueueEntryId: null)))
                    .ToArray();
                foreach (var track in customTracks)
                    fixture.ExtraOwnedTracks.Add(track.Track);
                VisualHarness.Navigate(view, width, "Music");
                Wait(window, () => !fixture.ViewModel.Music.IsLoading && fixture.ViewModel.Music.DisplayedTracks.Count > 12);
                VisualHarness.Pump(window);

                var page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                var library = page.FindControl<Border>("DesktopTrackLibrary")!;
                var contentWidth = library.Bounds.Width - 48;
                var wide = contentWidth >= 1100;
                Check(page.FindControl<Grid>("MusicWideHeader")!.IsVisible == wide,
                    $"{width}px music switches to wide headings at the shared content-width threshold");

                var custom = customTracks[^1];
                var scroll = page.FindControl<ScrollViewer>("DesktopMusicScroll")!;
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
                                    && (grid.DataContext as TrackViewModel)?.Id == custom.Id);
                var summaryName = wide ? "MusicTrackWideSummary" : "MusicTrackSummary";
                var summary = row.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == summaryName);
                Check(summary.IsEffectivelyVisible, $"{width}px row uses the correct layout for its content width");
                CheckCellsDoNotOverlap(summary, $"{width}px song row cells do not overlap");

                var edit = row.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled &&
                        Avalonia.Automation.AutomationProperties.GetName(button) == "Edit song");
                PageInteractionChecks.Click(window, edit);
                var editor = page.GetVisualDescendants().OfType<TrackEditorPage>()
                    .SingleOrDefault(control => control.IsEffectivelyVisible)
                    ?? throw new InvalidOperationException(
                        $"{width}px inline editor did not open. Route: {view.FindControl<ContentControl>("TrackEditorHost")?.IsVisible}, "
                        + $"selected: {fixture.ViewModel.Library.Editor.SelectedTrack?.Title}, "
                        + $"scroll: {scroll.Offset.Y}/{scroll.Extent.Height}, edit: {edit.Bounds}.");
                var editorGrid = editor.FindControl<Grid>("InlineEditorGrid")!;
                var editorTop = editor.TranslatePoint(default, scroll)!.Value.Y;
                Check(editorTop >= -1 && editorTop + editor.Bounds.Height <= scroll.Viewport.Height + 1,
                    $"{width}px opening the last row keeps the editor in view ({editorTop}, {scroll.Offset.Y})");
                VisualHarness.Capture(window, directory, $"native-music-inline-editor-{width}x844");
                CheckInlineAlignment(summary, editor, editorGrid, wide, width);

                var title = editor.FindControl<TextBox>("InlineTitleInput")!;
                PageInteractionChecks.Click(window, title);
                title.SelectAll();
                window.KeyTextInput("Unsaved geometry draft");
                VisualHarness.Pump(window);
                Check(title.Text == "Unsaved geometry draft", $"{width}px inline editor accepts an unsaved title");

                var cancel = editor.GetVisualDescendants().OfType<Button>()
                    .Single(button => button.Content as string == "Cancel" && button.IsEffectivelyVisible);
                if (wide)
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                else
                    PageInteractionChecks.Click(window, cancel);
                VisualHarness.Pump(window);

                page = (MusicPage)view.FindControl<ContentControl>("PageHost")!.Content!;
                row = page.GetVisualDescendants().OfType<Grid>()
                    .Single(grid => grid.Name == "MusicTrackRow"
                                    && (grid.DataContext as TrackViewModel)?.Id == custom.Id);
                scroll = page.FindControl<ScrollViewer>("DesktopMusicScroll")!;
                Check(!view.GetVisualDescendants().OfType<TrackEditorPage>().Any(control => control.IsEffectivelyVisible) &&
                      page.InlineEditor == null && row.IsEffectivelyVisible && custom.Title == new string('L', 200),
                    $"{width}px cancellation discards the unsaved title and restores its row");

                if (wide)
                    CheckWideRowPlayback(window, page, fixture.ViewModel, scroll);
                else
                    CheckCompactRowPlayback(window, page, fixture.ViewModel, scroll);

                VisualHarness.Capture(window, directory, $"native-music-geometry-{width}x844");
                window.Close();
                view.DisposeAsync().CompleteSynchronously();
            }
        }

        static void Wait(Window window, Func<bool> ready)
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

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        static void CheckCellsDoNotOverlap(Grid summary, string message)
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

        static void CheckInlineAlignment(Grid summary, TrackEditorPage editor, Grid editorGrid, bool wide, int width)
        {
            Check(editorGrid.ColumnDefinitions.Select(column => column.Width).SequenceEqual(
                    summary.ColumnDefinitions.Select(column => column.Width)),
                $"{width}px inline editor follows the active table columns");

            var row = (Grid)summary.Parent!;
            var genres = editor.FindControl<Control>("InlineTagsInput")!;
            var status = editor.FindControl<Control>("InlineStatusText")!;
            var duration = editor.FindControl<Control>("InlineDurationText")!;
            var cover = editor.FindControl<Button>("InlineCoverButton")!;
            var summaryGenres = summary.Children.OfType<ItemsControl>().Single();
            var summaryStatus = summary.Children.Single(control => control.Classes.Contains("track-status"));
            var summaryDuration = summary.Children.OfType<TextBlock>()
                .Single(control => Grid.GetColumn(control) == (wide ? 6 : 4));
            var summaryCover = summary.GetVisualDescendants().OfType<Border>()
                .Single(control => control.Classes.Contains("row-cover"));

            foreach (var (field, display) in new (Control, Control)[]
                     { (genres, summaryGenres), (status, summaryStatus), (duration, summaryDuration), (cover, summaryCover) })
            {
                Check(Grid.GetColumn(field) == Grid.GetColumn(display) || ReferenceEquals(field, cover),
                    $"{width}px {field.Name} uses the same column as the song row");

                // The compact WebApp row sizes its actions column as minmax(72px, max-content), so Save and Cancel
                // widen it while editing and the proportional columns give up that width. Only the wide table and
                // the fixed cover column keep their exact position.
                if (wide || ReferenceEquals(field, cover))
                {
                    var displayX = summary.Bounds.X + display.TranslatePoint(default, summary)!.Value.X;
                    var editX = field.TranslatePoint(default, row)!.Value.X;
                    Check(Math.Abs(displayX - editX) <= 2,
                        $"{width}px {field.Name} keeps its column when editing ({displayX} → {editX})");
                }
                else
                {
                    var columnStart = editorGrid.ColumnDefinitions.Take(Grid.GetColumn(field))
                        .Sum(column => column.ActualWidth);
                    var fieldStart = field.TranslatePoint(default, editorGrid)!.Value.X - field.Margin.Left;
                    Check(Math.Abs(fieldStart - columnStart) <= 2,
                        $"{width}px {field.Name} starts at its column in the edited row ({columnStart} → {fieldStart})");
                }

                var center = field.TranslatePoint(new Point(0, field.Bounds.Height / 2), editorGrid)!.Value.Y;
                Check(Math.Abs(center - editorGrid.Bounds.Height / 2) <= 1,
                    $"{width}px {field.Name} is vertically centered in the edited row");
            }

            if (!wide)
                CheckCompactEditColumns(summary, editor, editorGrid, width);
        }

        // Fixed columns keep their width while editing, and the actions column only grows to fit Save and Cancel.
        static void CheckCompactEditColumns(Grid summary, TrackEditorPage editor, Grid editorGrid, int width)
        {
            for (var index = 0; index < summary.ColumnDefinitions.Count; index++)
            {
                if (!summary.ColumnDefinitions[index].Width.IsAbsolute)
                    continue;

                Check(Math.Abs(editorGrid.ColumnDefinitions[index].ActualWidth
                               - summary.ColumnDefinitions[index].ActualWidth) <= 1,
                    $"{width}px fixed column {index} keeps its width while editing");
            }

            var actions = editor.FindControl<Control>("InlineEditorActions")!;
            var actionsColumn = Grid.GetColumn(actions);
            var editedWidth = editorGrid.ColumnDefinitions[actionsColumn].ActualWidth;
            var neededWidth = Math.Max(
                summary.ColumnDefinitions[actionsColumn].ActualWidth,
                actions.Bounds.Width + actions.Margin.Left + actions.Margin.Right + editorGrid.ColumnSpacing);
            Check(Math.Abs(editedWidth - neededWidth) <= 1,
                $"{width}px the actions column only grows to fit Save and Cancel ({editedWidth} vs {neededWidth})");
        }

        static void CheckWideRowPlayback(Window window, MusicPage page, MusifyViewModel viewModel,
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

        static Grid FindWideSummary(MusicPage page, Guid trackId) => page.GetVisualDescendants().OfType<Grid>()
            .Single(grid => grid.Name == "MusicTrackWideSummary"
                            && (grid.DataContext as TrackViewModel)?.Id == trackId);

        static void CheckCompactRowPlayback(Window window, MusicPage page, MusifyViewModel viewModel,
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
                                && (grid.DataContext as TrackViewModel)?.Id == track.Id);
            var status = row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "StatusText");
            PageInteractionChecks.Click(window, status);
            Wait(window, () => viewModel.Player.CurrentTrack?.Id == track.Id);
            Check(viewModel.Player.CurrentTrack?.Id == track.Id,
                "Compact row metadata pointer playback uses the fixture player");
        }
    }
}
