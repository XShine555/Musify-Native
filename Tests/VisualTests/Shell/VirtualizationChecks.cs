using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Favorites;
using Musify.Native.Pages.Player;
using Musify.Native.Pages.Profile;
using Musify.Native.Pages.Search;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.VisualTests.Shell
{
    static class VirtualizationChecks
    {
        const int StressRowCount = 500;

        public static void Run()
        {
            MeasureFavorites(1360, "DesktopTracks");
            MeasureFavorites(390, "MobileTracks");
            MeasureCollection(1360);
            MeasureCollection(390);
            MeasureNowPlaying(1360);
            MeasureNowPlaying(390);
            MeasureMobileAlbumEditor();
            MeasureSearch(390);
            MeasureProfileSongs(1360);
        }

        static void MeasureFavorites(int width, string listName)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Navigate(view, width, "Favorites");
            VisualHarness.Pump(window);

            var page = Page<FavoritesPage>(view);
            Report(window, $"Favorites {listName}", width, page.FindControl<ItemsControl>(listName)!,
                fixture.ViewModel.Favorites.DisplayedTracks);
            VisualHarness.Close(window, view);
        }

        static void MeasureCollection(int width)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Navigate(view, width, "Library");
            fixture.ViewModel.Catalog.Playlists[0].OpenCommand.ExecuteAsync(null).CompleteSynchronously();
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Pump(window);

            var page = Page<CollectionDetailPage>(view);
            var detail = (Musify.Native.Core.Pages.Collections.CollectionDetailViewModel)page.DataContext!;
            Report(window, "Collection TrackList", width, page.FindControl<ItemsControl>("TrackList")!,
                detail.DisplayedTracks);
            VisualHarness.Close(window, view);
        }

        static void MeasureNowPlaying(int width)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            fixture.ViewModel.Catalog.MyTracks.First(track => track.CanPlay).PlayCommand.ExecuteAsync(null)
                .CompleteSynchronously();
            VisualHarness.Pump(window);

            var cover = view.FindControl<PlayerBar>("PlayerBar")!.FindControl<Border>("CurrentCover")!;
            var center = cover.TranslatePoint(
                new Avalonia.Point(cover.Bounds.Width / 2, cover.Bounds.Height / 2),
                window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            VisualHarness.Pump(window);

            var page = view.GetVisualDescendants().OfType<NowPlayingPage>().Single();
            var queue = page.GetVisualDescendants().OfType<ItemsControl>()
                .First(items => ReferenceEquals(items.ItemsSource, fixture.ViewModel.Queue.UpcomingRows));
            Report(window, "NowPlaying queue", width, queue, fixture.ViewModel.Queue.UpcomingRows);
            VisualHarness.Close(window, view);
        }

        static void MeasureSearch(int width)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareSearch();
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            fixture.ViewModel.Search.Query = "midnight";
            fixture.Composition.NavigationService.Navigate(NativeRoute.Search, recordHistory: true);
            fixture.ViewModel.Search.SearchCommand.ExecuteAsync(null).CompleteSynchronously();
            VisualHarness.WaitUntilIdle(fixture.ViewModel);

            var page = Page<SearchPage>(view);
            var results = (SearchResultsViewModel)page.DataContext!;
            results.SelectCategoryCommand.Execute(SearchCategory.Songs);
            VisualHarness.Pump(window);
            Report(window, "Search SongResults", width, page.FindControl<ItemsControl>("SongResults")!, results.Songs);
            VisualHarness.Close(window, view);
        }

        static void MeasureProfileSongs(int width)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            fixture.Profile.LoadUserProfileAsync(VisualFixture.LayoutUserId, CancellationToken.None).CompleteSynchronously();
            VisualHarness.WaitUntilIdle(fixture.ViewModel);

            var page = Page<UserProfilePage>(view);
            var profile = (UserProfilePageViewModel)page.DataContext!;
            profile.ShowAllSongsCommand.ExecuteAsync(null).CompleteSynchronously();
            VisualHarness.Pump(window);
            Report(window, "Profile AllSongsList", width, page.FindControl<ItemsControl>("AllSongsList")!, fixture.Profile.AllTracks);
            VisualHarness.Close(window, view);
        }

        static void MeasureMobileAlbumEditor()
        {
            const int width = 390;
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, width);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            fixture.ViewModel.AlbumEditor.CreateCommand.Execute(null);
            VisualHarness.Pump(window);

            var editor = Page<AlbumEditorPage>(view);
            VisualHarness.Click(editor.FindControl<Button>("MobileSubmitButton")!);
            VisualHarness.Pump(window);
            Report(window, "AlbumEditor MobileAvailableSongs", width,
                editor.FindControl<ItemsControl>("MobileAvailableSongs")!,
                fixture.ViewModel.AlbumEditor.MatchingSongs);
            VisualHarness.Close(window, view);
        }

        static void Report<TRow>(Window window, string name, int width, ItemsControl list,
            ObservableCollection<TRow> rows)
            where TRow : class
        {
            for (var index = 0; index < StressRowCount; index++)
                rows.Add((TRow)(object)CreateTrack($"Virtualization stress {index + 1}"));

            var stopwatch = Stopwatch.StartNew();
            VisualHarness.Pump(window);
            stopwatch.Stop();

            var panel = list.ItemsPanelRoot;
            var realized = panel?.Children.Count ?? 0;
            var scroll = list.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
            var verdict = realized < rows.Count / 2 ? "VIRTUALIZED" : "ALL ROWS REALIZED";
            Console.WriteLine(
                $"{verdict}: {name} at {width}px - realized {realized} of {rows.Count} rows, " +
                $"panel {panel?.GetType().Name ?? "none"}, nearest scroll {scroll?.Name ?? "unnamed"} " +
                $"viewport {scroll?.Viewport.Height:0} extent {scroll?.Extent.Height:0}, " +
                $"layout after insert {stopwatch.ElapsedMilliseconds} ms");

            var pageScroll = list.GetVisualAncestors().OfType<ScrollViewer>()
                .LastOrDefault(candidate => candidate.Extent.Height > candidate.Viewport.Height + 1);
            if (pageScroll == null)
                return;

            pageScroll.Offset = new Vector(0, (pageScroll.Extent.Height - pageScroll.Viewport.Height) / 2);
            VisualHarness.Pump(window);

            var visibleRows = list.ItemsPanelRoot!.Children
                .Where(child => child.IsVisible && child.Bounds.Height > 0)
                .Select(child => (Row: child, Top: child.TranslatePoint(default, pageScroll)!.Value.Y))
                .Where(entry => entry.Top + entry.Row.Bounds.Height > 0 && entry.Top < pageScroll.Viewport.Height)
                .ToArray();
            var firstTitle = (visibleRows.FirstOrDefault().Row?.DataContext as TrackViewModel)?.Title ?? "none";
            Console.WriteLine(
                $"    scrolled {pageScroll.Name ?? "unnamed"} to the middle: realized {list.ItemsPanelRoot.Children.Count}, " +
                $"{visibleRows.Length} rows inside the viewport of {rows.Count}, first visible '{firstTitle}'");
        }

        static TrackViewModel CreateTrack(string title)
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var track = new Track(Guid.NewGuid(), title, "Visual Audit", TrackAudioStatus.Completed, 180, 0, now, now,
                "layout-sample", ["Pop"], IsExplicit: false);

            return new TrackViewModel(
                track,
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null));
        }

        static T Page<T>(MainView view)
            where T : Control =>
            view.FindControl<ContentControl>("PageHost")!.Content is T page
                ? page
                : throw new InvalidOperationException($"Expected {typeof(T).Name} in the page host.");
    }
}
