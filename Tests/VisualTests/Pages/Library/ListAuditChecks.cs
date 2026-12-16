using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Collections;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Albums;
using Musify.Native.Pages.Collections;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Favorites;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Music;
using Musify.Native.Pages.Profile;

namespace Musify.Native.VisualTests.Pages.Library
{
    static class ListAuditChecks
    {
        public static void Run(string directory)
        {
            CheckDesktopMusicRowsAndScroll(directory);
            CheckCompactMusicScroll();
            CheckCompactFavoritesScroll();
            foreach (var (width, height) in new ViewportSize[]
                         { new ViewportSize(1025, 560), new ViewportSize(1025, 480), new ViewportSize(390, 520) })
                CheckCollectionScroll(width, height);
            foreach (var (width, height) in new ViewportSize[] { new ViewportSize(1025, 560), new ViewportSize(390, 520) })
                CheckLibraryAndAlbumGalleries(directory, width, height);
            foreach (var (width, height) in new ViewportSize[] { new ViewportSize(1025, 560), new ViewportSize(390, 520) })
                CheckProfileScroll(width, height);
            CheckEmptyOwnerProfile();
            CheckMusicFilters();
            Console.WriteLine(
                "PASS: Long lists, gallery and profile scrolling, narrow row actions, empty owner profile and music filters.");
        }

        static void CheckMusicFilters()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1025, 560);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);
            PageInteractionChecks.Navigate(window, view, 1025, "Music");

            var page = Page<MusicPage>(view);
            var search = page.FindControl<TextBox>("SongSearch")!;
            Click(window, search);
            window.KeyTextInput("No fixture match");
            Wait(window, () => fixture.ViewModel.Music.HasNoMatchingTracks);
            Require(page.FindControl<TextBlock>("NoMatchingTracks")!.IsVisible,
                "Music text filter visibly reports no matching songs");
            search.SelectAll();
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Pump(window);

            var status = page.FindControl<ComboBox>("StatusFilter")!;
            Click(window, status);
            window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Wait(window, () => !fixture.ViewModel.Music.IsLoading);
            var results = page.FindControl<ItemsControl>("DesktopTracks")!.Items.Cast<TrackViewModel>().ToArray();
            Require(results.Length == 1 && results[0].Title == "Something for You",
                "The error status filter selects only the failed song through keyboard interaction");
            Close(window, view);
        }

        static void CheckDesktopMusicRowsAndScroll(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1025, 560);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.MyTracks.Count > 0);
            StartPlayer(fixture.ViewModel);

            var longTags = Enumerable.Range(0, 12).Select(index => $"Genre{index}LongName").ToArray();
            var longTrack = CreateTrack("Long desktop music title that must remain reachable", longTags);
            fixture.LeadingOwnedTrack = longTrack.Track;
            for (var index = 0; index < 80; index++)
                fixture.ExtraOwnedTracks.Add(CreateTrack($"Desktop music stress {index + 1}", ["Pop"]).Track);
            VisualHarness.Navigate(view, 1025, "Music");
            Wait(window, () => fixture.ViewModel.Music.DisplayedTracks.Count == 50);

            var page = Page<MusicPage>(view);
            var items = page.FindControl<ItemsControl>("DesktopTracks")!;
            var scroll = page.FindControl<ScrollViewer>("DesktopMusicScroll")!;
            Require(items.GetVisualDescendants().OfType<Grid>().Count(grid => grid.Name == "MusicTrackWideSummary") < 50,
                "Desktop Music virtualizes the first page");
            Grid[] RealizedRows() => items.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.Name == "MusicTrackWideSummary" && grid.IsEffectivelyVisible
                               && grid.DataContext is TrackViewModel)
                .OrderBy(grid => grid.TranslatePoint(default, window)!.Value.Y)
                .ToArray();
            var rows = RealizedRows();
            var expandedRow = rows.SingleOrDefault(row => ((TrackViewModel)row.DataContext!).Title == longTrack.Title)
                ?? throw new InvalidOperationException(
                    $"Music did not materialize the long row at offset {scroll.Offset.Y}. Visible rows: "
                    + string.Join(", ", rows.Select(row => ((TrackViewModel)row.DataContext!).Title)));
            Require(expandedRow.Bounds.Height == 72, "Long genre lists keep the desktop music row at 72 pixels");
            // The page scrolls as a whole, so the row starts below the page header and the filters.
            var expandedTop = expandedRow.TranslatePoint(default, scroll)!.Value.Y + scroll.Offset.Y;
            scroll.Offset = new Vector(
                0,
                Math.Max(0, expandedTop + expandedRow.Bounds.Height - scroll.Viewport.Height / 2));
            Pump(window);
            rows = RealizedRows();

            // Scrolling can recycle the row's container, so the expanded row is found again by its track.
            expandedRow = rows.Single(row => ((TrackViewModel)row.DataContext!).Title == longTrack.Title);
            var nextRow = rows.First(row =>
                row.TranslatePoint(default, window)!.Value.Y > expandedRow.TranslatePoint(default, window)!.Value.Y);
            Require(nextRow.TranslatePoint(default, window)!.Value.Y
                    >= expandedRow.TranslatePoint(new Point(0, expandedRow.Bounds.Height), window)!.Value.Y - 1,
                "Expanded desktop music rows do not overlap the next row");

            ScrollToEnd(window, scroll);
            Require(fixture.ViewModel.Music.DisplayedTracks.Count > 50,
                "Desktop Music fetches another Web API page while scrolling");
            var lastTrack = fixture.ViewModel.Music.DisplayedTracks[^1];
            var lastRow = items.GetVisualDescendants().OfType<Grid>().Single(grid =>
                grid.Name == "MusicTrackWideSummary" && grid.DataContext is TrackViewModel track && track.Id == lastTrack.Id);
            var lastEdit = lastRow.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiText.EditSong);
            var lastDelete = lastRow.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiText.DeleteSong);
            VerifyControlInsideViewport(scroll, lastEdit);
            VerifyControlInsideViewport(scroll, lastDelete);
            VisualHarness.Capture(window, directory, "native-list-audit-music-1025x560");

            Click(window, lastEdit);
            var dialogHost = view.FindControl<ContentControl>("TrackEditorHost")!;
            Require(dialogHost.IsVisible && dialogHost.Content is TrackEditorPage && lastRow.IsVisible,
                "The last desktop Music row opens the song dialog and keeps its read-only summary");
            fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
            Pump(window);
            Close(window, view);
        }

        static void CheckCompactMusicScroll()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            for (var index = 0; index < 55; index++)
                fixture.ExtraOwnedTracks.Add(CreateTrack($"Compact music {index + 1}", ["Pop"]).Track);

            var view = new MainView(fixture.Composition);
            var window = Show(view, 390, 520);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            VisualHarness.Navigate(view, 390, "Music");
            Wait(window, () => fixture.ViewModel.Music.DisplayedTracks.Count == 50);

            var page = Page<MusicPage>(view);
            var scroll = page.FindControl<ScrollViewer>("MobileTracksScroll")!;
            ScrollToEnd(window, scroll);
            Require(fixture.ViewModel.Music.DisplayedTracks[^1].Title == "Compact music 55",
                "Compact Music fetches the remaining tracks when scrolled to the end");
            Close(window, view);
        }

        static void CheckCompactFavoritesScroll()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 390, 520);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.FavoriteTracks.Count > 0);
            VisualHarness.Navigate(view, 390, "Favorites");
            Pump(window);

            // The favorites view refreshes once per library snapshot, so the stress rows go straight to the view.
            AddTracks(fixture.ViewModel.Favorites.DisplayedTracks, 80, "Compact favorite stress");
            Pump(window);

            var page = Page<FavoritesPage>(view);
            var scroll = page.FindControl<ScrollViewer>("MobileTracksScroll")!;
            var tracks = page.FindControl<ItemsControl>("MobileTracks")!;
            var lastTrack = fixture.ViewModel.Favorites.DisplayedTracks[^1];
            // The row and its inner layout share the track as data context; the first match is the outer row.
            VerifyLastRowReachable(window, scroll, () => tracks.GetVisualDescendants().OfType<Grid>()
                .First(grid => grid.IsEffectivelyVisible && ReferenceEquals(grid.DataContext, lastTrack)));
            Close(window, view);
        }

        static void CheckCollectionScroll(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            VisualHarness.Navigate(view, width, "Library");
            fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync(null).CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.SelectedCollection != null);
            Pump(window);

            var page = Page<CollectionDetailPage>(view);
            var scroll = page.FindControl<ScrollViewer>("CollectionScroll")!;
            var trackList = page.FindControl<ItemsControl>("TrackList")!;
            var detail = (CollectionDetailViewModel)page.DataContext!;

            // The detail view refreshes once per collection load, so the stress rows go straight to the view.
            AddTracks(detail.DisplayedTracks, 100, "Collection stress");
            Pump(window);
            Require(scroll.Viewport.Height > 0,
                $"Collection page retains a usable viewport at {width}x{height} with the player visible");

            var lastTrack = detail.DisplayedTracks[^1];
            VerifyLastRowReachable(window, scroll, () => trackList.GetVisualDescendants().OfType<Grid>()
                .Single(grid => grid.Classes.Contains("collection-row")
                                && grid.IsEffectivelyVisible
                                && ReferenceEquals(grid.DataContext, lastTrack)));
            Close(window, view);
        }

        static void CheckLibraryAndAlbumGalleries(string directory, int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            for (var index = 1; index <= 20; index++)
                fixture.ViewModel.Library.Playlists.Add(CreatePlaylistCollection($"Audit playlist {index}"));
            for (var index = 1; index <= 20; index++)
                fixture.ViewModel.Library.Albums.Add(CreateAlbumCollection($"Audit album {index}"));
            Pump(window);

            VisualHarness.Navigate(view, width, "Library");
            Pump(window);
            var library = Page<LibraryPage>(view);
            var libraryScroll = library.FindControl<ScrollViewer>("LibraryScroll")!;
            // The desktop gallery virtualizes its cards, so the item count proves the fixture and the last card is
            // looked up once it has been scrolled into view.
            Require(library.FindControl<ItemsControl>("PlaylistGallery")!.ItemCount >= 20,
                $"Library displays the full 20-card fixture at {width}px");
            if (width > 1024)
            {
                var galleryScroll = library.FindControl<ScrollViewer>("PlaylistGalleryScroll")!;
                var wheelPoint = galleryScroll.TranslatePoint(
                    new Point(galleryScroll.Viewport.Width / 2, galleryScroll.Viewport.Height / 2),
                    window)!.Value;
                for (var attempt = 0;
                     attempt < 40 && galleryScroll.Offset.X < galleryScroll.Extent.Width - galleryScroll.Viewport.Width - 1;
                     attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(-480, 0), RawInputModifiers.None);
                    Pump(window);
                }

                Require(galleryScroll.Offset.X >= galleryScroll.Extent.Width - galleryScroll.Viewport.Width - 1,
                    "Horizontal wheel reaches the twentieth desktop playlist");
            }

            VerifyLastRowReachable(window, libraryScroll, () => FindGalleryCard(library, "Audit playlist 20"));
            VerifyCardInsideViewport(libraryScroll, FindGalleryCard(library, "Audit playlist 20"));
            VisualHarness.Capture(window, directory, $"native-list-audit-library-{width}x{height}");

            VisualHarness.Navigate(view, width, "Albums");
            Pump(window);
            var albums = Page<AlbumsPage>(view);
            var albumScroll = albums.FindControl<ScrollViewer>("AlbumScroll")!;
            var albumGallery = albums.FindControl<ItemsControl>(width > 1024 ? "AlbumGallery" : "MobileAlbumGallery")!;
            Require(albumGallery.ItemCount >= 20, $"Albums displays the full 20-card fixture at {width}px");
            if (width > 1024)
            {
                Require(albumScroll.Extent.Width > albumScroll.Viewport.Width,
                    "Desktop albums gallery has horizontal overflow for the full album list");
                var wheelPoint = albumScroll.TranslatePoint(
                    new Point(albumScroll.Viewport.Width / 2, albumScroll.Viewport.Height / 2),
                    window)!.Value;
                for (var attempt = 0;
                     attempt < 40 && albumScroll.Offset.X < albumScroll.Extent.Width - albumScroll.Viewport.Width - 1;
                     attempt++)
                {
                    window.MouseWheel(wheelPoint, new Vector(-480, 0), RawInputModifiers.None);
                    Pump(window);
                }

                Require(albumScroll.Offset.X >= albumScroll.Extent.Width - albumScroll.Viewport.Width - 1,
                    "Horizontal scrolling reaches the last desktop album");

                var verticalWheelPoint = albumScroll.TranslatePoint(
                    new Point(albumScroll.Viewport.Width / 2, albumScroll.Viewport.Height / 2),
                    window)!.Value;
                for (var attempt = 0;
                     attempt < 20 && albumScroll.Offset.Y < albumScroll.Extent.Height - albumScroll.Viewport.Height - 1;
                     attempt++)
                {
                    window.MouseWheel(verticalWheelPoint, new Vector(0, -480), RawInputModifiers.None);
                    Pump(window);
                }
            }
            else
            {
                VerifyLastRowReachable(window, albumScroll, () => FindGalleryCard(albums, "Audit album 20"));
            }

            VerifyCardInsideViewport(albumScroll, FindGalleryCard(albums, "Audit album 20"));
            VisualHarness.Capture(window, directory, $"native-list-audit-albums-{width}x{height}");
            Close(window, view);
        }

        static void CheckProfileScroll(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.Profile.ProfileUser != null);
            StartPlayer(fixture.ViewModel);
            for (var index = 1; index <= 30; index++)
                fixture.Profile.ProfileTracks.Add(CreateTrack($"Audit profile track {index}", ["Pop"]));
            for (var index = fixture.Profile.ProfilePlaylists.Count + 1; index <= 8; index++)
                fixture.Profile.ProfilePlaylists.Add(CreatePlaylistCollection($"Audit profile playlist {index}"));
            for (var index = fixture.Profile.ProfileAlbums.Count + 1; index <= 8; index++)
                fixture.Profile.ProfileAlbums.Add(CreateAlbumCollection($"Audit profile album {index}"));
            Pump(window);

            var page = Page<UserProfilePage>(view);
            var scroll = page.GetVisualDescendants().OfType<ScrollViewer>().Single();
            var lastAlbumCard = page.FindControl<ItemsControl>("AlbumsGallery")!.GetVisualDescendants().OfType<Button>()
                .Last();
            VerifyLastRowReachable(window, scroll, lastAlbumCard);
            var lastAlbum = page.FindControl<ItemsControl>("AlbumsGallery")!.GetVisualDescendants().OfType<Button>()
                .Single(button => (button.DataContext as CollectionViewModel)?.Title == "Audit profile album 8");
            VerifyControlInsideViewport(scroll, lastAlbum);
            Require(fixture.Profile.ProfilePlaylists.Count == 8 && fixture.Profile.ProfileAlbums.Count == 8,
                "Profile fixture contains eight playlists and eight albums");
            Close(window, view);
        }

        static void CheckEmptyOwnerProfile()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1360, 844);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.Profile.ProfileUser != null);
            StartPlayer(fixture.ViewModel);
            fixture.Profile.ProfileTracks.Clear();
            fixture.Profile.ProfileAlbums.Clear();
            fixture.Profile.ProfilePlaylists.Clear();
            Pump(window);

            var page = Page<UserProfilePage>(view);
            Require(fixture.Profile.IsOwnProfile, "Profile fixture is the signed-in owner");
            Require(!page.FindControl<Border>("EmptyProfile")!.IsVisible,
                "Empty visitor state is hidden for an empty owner profile");
            Require(page.FindControl<StackPanel>("PlaylistsSection")!.IsVisible &&
                    page.FindControl<StackPanel>("CreatedSongsSection")!.IsVisible &&
                    page.FindControl<StackPanel>("AlbumsSection")!.IsVisible,
                "Empty owner profile retains the WebApp content sections");
            Close(window, view);
        }

        static TrackViewModel CreateTrack(string title, IReadOnlyList<string> tags)
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var track = new Track(Guid.NewGuid(), title, "Visual Audit", TrackAudioStatus.Completed, 180, 0, now, now,
                "layout-sample", tags, IsExplicit: false);
            return new TrackViewModel(
                track,
                new InertViewModelActions(),
                new TrackRowOptions(IsLiked: false, Cover: null, QueueEntryId: null));
        }

        static void StartPlayer(MusifyViewModel viewModel)
        {
            var track = viewModel.Library.MyTracks.FirstOrDefault(candidate => candidate.CanPlay)
                ?? throw new InvalidOperationException("The filled fixture has no playable track.");
            track.PlayCommand.ExecuteAsync(null).CompleteSynchronously();
        }

        static CollectionViewModel CreatePlaylistCollection(string title)
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var playlist = new Playlist(Guid.NewGuid(), title, null, null, null, null, PlaylistVisibility.Public, now, now,
                Array.Empty<Guid>());
            return new CollectionViewModel(
                title,
                null,
                0,
                new InertViewModelActions(),
                playlist: playlist,
                album: null,
                mix: null,
                cover: null,
                artistName: null);
        }

        static CollectionViewModel CreateAlbumCollection(string title)
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var album = new Album(Guid.NewGuid(), title, null, null, "layout-sample", 0,
                null, null, null, now, now, Array.Empty<Guid>());
            return new CollectionViewModel(
                title,
                null,
                0,
                new InertViewModelActions(),
                album: album,
                playlist: null,
                mix: null,
                cover: null,
                artistName: null);
        }

        static void AddTracks(System.Collections.ObjectModel.ObservableCollection<TrackViewModel> target,
            int count, string prefix)
        {
            for (var index = 0; index < count; index++)
                target.Add(CreateTrack($"{prefix} {index + 1}", ["Pop"]));
        }

        static void VerifyLastRowReachable(Window window, ScrollViewer scroll, Control lastRow) =>
            VerifyLastRowReachable(window, scroll, () => lastRow);

        // A virtualized list only realizes its last row after scrolling, so the row is looked up afterwards.
        static void VerifyLastRowReachable(Window window, ScrollViewer scroll, Func<Control> findLastRow)
        {
            ScrollToEnd(window, scroll);
            var lastRow = findLastRow();

            var bottom = lastRow.TranslatePoint(new Point(0, lastRow.Bounds.Height), scroll)!.Value.Y;
            Require(bottom <= scroll.Viewport.Height + 2 && bottom > 0,
                $"The last row is reachable in {scroll.Name} after scrolling to the end (bottom={bottom})");
        }

        static void ScrollToEnd(Window window, ScrollViewer scroll)
        {
            Pump(window);
            Require(scroll.Viewport.Height > 0 && scroll.Extent.Height > scroll.Viewport.Height,
                $"{scroll.Name} has a scrollable viewport for the long fixture");

            var pointer = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0;
                 attempt < 40 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                 attempt++)
            {
                window.MouseWheel(pointer, new Vector(0, -480), RawInputModifiers.None);
                Pump(window);
            }

            Require(scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1,
                $"Pointer wheel reaches the end of {scroll.Name}");

        }

        static void VerifyControlInsideViewport(ScrollViewer scroll, Control control)
        {
            Require(IsControlInsideViewport(scroll, control),
                $"{control.Name ?? AutomationProperties.GetName(control)} is fully inside the visible viewport");
        }

        static Button FindGalleryCard(Control page, string title) =>
            page.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.IsEffectivelyVisible
                    && button.Classes.Contains("library-gallery-card")
                    && button.DataContext is CollectionViewModel collection
                    && collection.Title == title);

        static void VerifyCardInsideViewport(ScrollViewer scroll, Control card)
        {
            var origin = card.TranslatePoint(default, scroll)!.Value;
            Require(origin.X >= 0 && origin.X + card.Bounds.Width <= scroll.Viewport.Width + 1,
                "Gallery cards fit horizontally without hiding their title or actions");
            Require(origin.Y + card.Bounds.Height <= scroll.Viewport.Height + 1 && origin.Y + card.Bounds.Height > 0,
                "The final gallery card's title remains reachable in a short viewport");
        }

        static bool IsControlInsideViewport(ScrollViewer scroll, Control control)
        {
            var origin = control.TranslatePoint(default, scroll)!.Value;
            return origin.X >= 0 && origin.Y >= 0
                   && origin.X + control.Bounds.Width <= scroll.Viewport.Width + 1
                   && origin.Y + control.Bounds.Height <= scroll.Viewport.Height + 1;
        }

        static void Click(Window window, Control control)
        {
            control.BringIntoView();
            Pump(window);
            var point = control.TranslatePoint(
                new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
                window)!.Value;
            window.MouseMove(point, RawInputModifiers.None);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);

            Pump(window);
        }

        static T Page<T>(MainView view) where T : Control =>
            view.FindControl<ContentControl>("PageHost")!.Content is T page
                ? page
                : throw new InvalidOperationException($"Expected {typeof(T).Name} in the page host.");

        static Window Show(MainView view, int width, int height)
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Pump(window);
            return window;
        }

        static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                Pump(window);
                if (ready())
                    return;
                Thread.Sleep(10);
            } while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("List audit fixture did not become ready.");
        }

        static void Pump(Window window)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        static void Close(Window window, MainView view)
        {
            window.Close();
            view.DisposeAsync().CompleteSynchronously();
            Dispatcher.UIThread.RunJobs();
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
