using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Core.Models.Albums;
using Native.Core.Models.Shared;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;
using Native.Features.Profile;
using Native.Core.ViewModels;
using Native.Features.Albums;
using Native.Features.Collections;
using Native.Features.Editors;
using Native.Features.Favorites;
using Native.Features.Library;
using Native.Features.Music;

namespace Native.VisualTests.Features.Library
{
    internal static class ListAuditChecks
    {
        public static void Run(string directory)
        {
            CheckDesktopMusicRowsAndScroll(directory);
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

        private static void CheckMusicFilters()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1025, 560);
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);
            PageInteractionChecks.Navigate(window, view, 1025, "Music");

            var page = Page<MusicPage>(view);
            var search = page.FindControl<TextBox>("SongSearch")!;
            Click(window, search);
            window.KeyTextInput("No fixture match");
            Pump(window);
            Require(page.FindControl<TextBlock>("NoMatchingTracks")!.IsVisible,
                "Music text filter visibly reports no matching songs");
            search.SelectAll();
            window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            Pump(window);

            var status = page.FindControl<ComboBox>("StatusFilter")!;
            Click(window, status);
            window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Pump(window);
            var results = page.FindControl<ItemsControl>("DesktopTracks")!.Items.Cast<TrackViewModel>().ToArray();
            Require(results.Length == 1 && results[0].Title == "Something for You",
                "The error status filter selects only the failed song through keyboard interaction");
            Close(window, view);
        }

        private static void CheckDesktopMusicRowsAndScroll(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1025, 560);
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);
            StartPlayer(fixture.ViewModel);

            var longTags = Enumerable.Range(0, 12).Select(index => $"Genre{index}LongName").ToArray();
            var longTrack = CreateTrack("Long desktop music title that must remain reachable", longTags);
            fixture.ViewModel.Library.MyTracks.Add(longTrack);
            AddTracks(fixture.ViewModel.Library.MyTracks, 80, "Desktop music stress");
            VisualHarness.Navigate(view, 1025, "Music");
            Pump(window);

            var page = Page<MusicPage>(view);
            var rows = page.FindControl<ItemsControl>("DesktopTracks")!.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.Name == "MusicTrackSummary" && grid.IsEffectivelyVisible
                               && grid.DataContext is TrackViewModel)
                .OrderBy(grid => grid.TranslatePoint(default, window)!.Value.Y)
                .ToArray();
            Require(rows.Length >= 80, "Long desktop music fixture creates enough rows to scroll");
            var expandedRow = rows.Single(row => ((TrackViewModel)row.DataContext!).Title == longTrack.Title);
            Require(expandedRow.Bounds.Height > 88, "Desktop music rows grow to show wrapped genre chips");
            var nextRow = rows.First(row =>
                row.TranslatePoint(default, window)!.Value.Y > expandedRow.TranslatePoint(default, window)!.Value.Y);
            Require(nextRow.TranslatePoint(default, window)!.Value.Y
                    >= expandedRow.TranslatePoint(new Point(0, expandedRow.Bounds.Height), window)!.Value.Y - 1,
                "Expanded desktop music rows do not overlap the next row");

            var scroll = page.FindControl<ScrollViewer>("DesktopTracksScroll")!;
            VerifyLastRowReachable(window, scroll, rows[^1]);
            var lastEdit = rows[^1].GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Edit song");
            var lastDelete = rows[^1].GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Delete song");
            VerifyControlInsideViewport(scroll, lastEdit);
            VerifyControlInsideViewport(scroll, lastDelete);
            VisualHarness.Capture(window, directory, "native-list-audit-music-1025x560");

            Click(window, lastEdit);
            var inlineHost = page.FindControl<ItemsControl>("DesktopTracks")!.GetVisualDescendants()
                .OfType<ContentControl>()
                .Single(control => control.Name == "InlineEditorHost"
                                   && control.DataContext is TrackViewModel track
                                   && track.Id == ((TrackViewModel)rows[^1].DataContext!).Id);
            Require(inlineHost.IsVisible && inlineHost.Content is TrackEditorPage && !rows[^1].IsVisible,
                "The last desktop Music row opens its inline editor by pointer at 1025px");
            fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
            Pump(window);
            Close(window, view);
        }

        private static void CheckCompactFavoritesScroll()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 390, 520);
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.FavoriteTracks.Count > 0);
            AddTracks(fixture.ViewModel.Library.FavoriteTracks, 80, "Compact favorite stress");
            VisualHarness.Navigate(view, 390, "Favorites");
            Pump(window);

            var page = Page<FavoritesPage>(view);
            var scroll = page.FindControl<ScrollViewer>("MobileTracksScroll")!;
            var lastRow = page.FindControl<ItemsControl>("MobileTracks")!.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.DataContext is TrackViewModel)
                .OrderBy(grid => grid.TranslatePoint(default, window)!.Value.Y)
                .Last();
            VerifyLastRowReachable(window, scroll, lastRow);
            Close(window, view);
        }

        private static void CheckCollectionScroll(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            VisualHarness.Navigate(view, width, "Library");
            fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync().GetAwaiter().GetResult();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.SelectedCollection != null);
            AddTracks(fixture.ViewModel.Library.SelectedCollection!.Tracks, 100, "Collection stress");
            Pump(window);

            var page = Page<CollectionDetailPage>(view);
            var scroll = page.FindControl<ScrollViewer>("CollectionScroll")!;
            var rows = page.FindControl<ItemsControl>("TrackList")!.GetVisualDescendants().OfType<Grid>()
                .Where(grid => grid.Classes.Contains("collection-row"))
                .OrderBy(grid => grid.TranslatePoint(default, window)!.Value.Y)
                .ToArray();
            Require(rows.Length >= 100, "Collection detail contains the full long track list");
            Require(scroll.Viewport.Height > 0,
                $"Collection page retains a usable viewport at {width}x{height} with the player visible");
            VerifyLastRowReachable(window, scroll, rows[^1]);
            Close(window, view);
        }

        private static void CheckLibraryAndAlbumGalleries(string directory, int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.Playlists.Count > 0);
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
            var playlists = library.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("library-gallery-card")).ToArray();
            Require(playlists.Length >= 20, $"Library displays the full 20-card fixture at {width}px");
            var lastPlaylist = playlists.Single(button =>
                button.DataContext is CollectionViewModel collection && collection.Title == "Audit playlist 20");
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

            VerifyLastRowReachable(window, libraryScroll, lastPlaylist);
            VerifyCardInsideViewport(libraryScroll, lastPlaylist);
            VisualHarness.Capture(window, directory, $"native-list-audit-library-{width}x{height}");

            VisualHarness.Navigate(view, width, "Albums");
            Pump(window);
            var albums = Page<AlbumsPage>(view);
            var albumScroll = albums.FindControl<ScrollViewer>("AlbumScroll")!;
            var albumCards = albums.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.Classes.Contains("library-gallery-card"))
                .ToArray();
            Require(albumCards.Length >= 20, $"Albums displays the full 20-card fixture at {width}px");
            var lastAlbum = albumCards.Single(button =>
                button.DataContext is CollectionViewModel collection && collection.Title == "Audit album 20");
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
                VerifyLastRowReachable(window, albumScroll, lastAlbum);
            }

            VerifyCardInsideViewport(albumScroll, lastAlbum);
            VisualHarness.Capture(window, directory, $"native-list-audit-albums-{width}x{height}");
            Close(window, view);
        }

        private static void CheckProfileScroll(int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.IsBusy);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.Profile.ProfileUser != null);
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
                .Single(button => button.DataContext is CollectionViewModel collection
                                  && collection.Title == "Audit profile album 8");
            VerifyControlInsideViewport(scroll, lastAlbum);
            Require(fixture.Profile.ProfilePlaylists.Count == 8 && fixture.Profile.ProfileAlbums.Count == 8,
                "Profile fixture contains eight playlists and eight albums");
            Close(window, view);
        }

        private static void CheckEmptyOwnerProfile()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1360, 844);
            Wait(window, () => !fixture.ViewModel.IsBusy);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            Wait(window, () => !fixture.ViewModel.IsBusy && fixture.Profile.ProfileUser != null);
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

        private static TrackViewModel CreateTrack(string title, IReadOnlyList<string> tags)
        {
            var now = DateTime.UtcNow;
            var track = new Track(Guid.NewGuid(), title, "Visual Audit", "Completed", 180, 0, now, now,
                "layout-sample", tags, IsExplicit:false);
            return new TrackViewModel(
                track,
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                isLiked: false,
                coverUrl: null,
                queueEntryId: null,
                selectQueueEntry: null,
                canSelectQueueEntry: null);
        }

        private static void StartPlayer(MusifyViewModel viewModel)
        {
            var track = viewModel.Library.MyTracks.FirstOrDefault(candidate => candidate.CanPlay)
                ?? throw new InvalidOperationException("The filled fixture has no playable track.");
            track.PlayCommand.ExecuteAsync().GetAwaiter().GetResult();
        }

        private static CollectionViewModel CreatePlaylistCollection(string title)
        {
            var now = DateTime.UtcNow;
            var playlist = new Playlist(Guid.NewGuid(), title, null, null, null, null, "Public", now, now,
                Array.Empty<Guid>());
            return new CollectionViewModel(
                title,
                null,
                0,
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                playlist: playlist,
                album: null,
                mix: null,
                coverUrl: null,
                artistName: null);
        }

        private static CollectionViewModel CreateAlbumCollection(string title)
        {
            var now = DateTime.UtcNow;
            var album = new Album(Guid.NewGuid(), title, null, null, "layout-sample", 0,
                null, null, null, now, now, Array.Empty<Guid>());
            return new CollectionViewModel(
                title,
                null,
                0,
                _ => Task.CompletedTask,
                _ => Task.CompletedTask,
                album: album,
                playlist: null,
                mix: null,
                coverUrl: null,
                artistName: null);
        }

        private static void AddTracks(System.Collections.ObjectModel.ObservableCollection<TrackViewModel> target,
            int count, string prefix)
        {
            for (var index = 0; index < count; index++)
                target.Add(CreateTrack($"{prefix} {index + 1}", ["Pop"]));
        }

        private static void VerifyLastRowReachable(Window window, ScrollViewer scroll, Control lastRow)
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

            var bottom = lastRow.TranslatePoint(new Point(0, lastRow.Bounds.Height), scroll)!.Value.Y;
            Require(bottom <= scroll.Viewport.Height + 2 && bottom > 0,
                $"The last row is reachable in {scroll.Name} after scrolling to the end (bottom={bottom})");
        }

        private static void VerifyControlInsideViewport(ScrollViewer scroll, Control control)
        {
            Require(IsControlInsideViewport(scroll, control),
                $"{control.Name ?? AutomationProperties.GetName(control)} is fully inside the visible viewport");
        }

        private static void VerifyCardInsideViewport(ScrollViewer scroll, Control card)
        {
            var origin = card.TranslatePoint(default, scroll)!.Value;
            Require(origin.X >= 0 && origin.X + card.Bounds.Width <= scroll.Viewport.Width + 1,
                "Gallery cards fit horizontally without hiding their title or actions");
            Require(origin.Y + card.Bounds.Height <= scroll.Viewport.Height + 1 && origin.Y + card.Bounds.Height > 0,
                "The final gallery card's title remains reachable in a short viewport");
        }

        private static bool IsControlInsideViewport(ScrollViewer scroll, Control control)
        {
            var origin = control.TranslatePoint(default, scroll)!.Value;
            return origin.X >= 0 && origin.Y >= 0
                   && origin.X + control.Bounds.Width <= scroll.Viewport.Width + 1
                   && origin.Y + control.Bounds.Height <= scroll.Viewport.Height + 1;
        }

        private static void Click(Window window, Control control)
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

        private static T Page<T>(MainView view) where T : Control =>
            (view.FindControl<ContentControl>("PageHost")!.Content as T)
            ?? throw new InvalidOperationException($"Expected {typeof(T).Name} in the page host.");

        private static Window Show(MainView view, int width, int height)
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Pump(window);
            return window;
        }

        private static void Wait(Window window, Func<bool> ready)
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

        private static void Pump(Window window)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        private static void Close(Window window, MainView view)
        {
            window.Close();
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
