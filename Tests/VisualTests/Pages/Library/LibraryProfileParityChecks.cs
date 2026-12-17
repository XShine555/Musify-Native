using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Library;
using Musify.Native.Pages.Profile;
using Musify.Native.Shared.Components.Layout;

namespace Musify.Native.VisualTests.Pages.Library
{
    static class LibraryProfileParityChecks
    {
        public static void Run(string directory)
        {
            CheckDesktopLibraryScrolling(directory);
            CheckTabletLibraryGrid(directory);
            CheckPhoneLibraryGrid(directory);
            CheckTabletProfileGrid(directory);
            CheckPhoneProfileLayout(directory);
            Console.WriteLine("PASS: Desktop Library overflow, tablet Library/Profile grids and phone Profile layout.");
        }

        static void CheckDesktopLibraryScrolling(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1360, 844);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            AddPlaylists(fixture.ViewModel.Library.Playlists, 20, "Desktop parity playlist", longTitles: false);
            VisualHarness.Navigate(view, 1360, "Library");
            VisualHarness.Pump(window);

            var page = Page<LibraryPage>(view);
            var scroll = page.FindControl<ScrollViewer>("PlaylistGalleryScroll")!;
            var gallery = page.FindControl<ItemsControl>("PlaylistGallery")!;
            // The gallery virtualizes its cards: the item count proves the fixture, and the last card exists only
            // once the gallery has been scrolled to its end.
            Require(gallery.ItemCount >= 20, "Desktop Library displays all twenty fixture playlists");
            Require(gallery.ItemsPanelRoot is VirtualizingStackPanel panel
                    && panel.Orientation == Avalonia.Layout.Orientation.Horizontal,
                "Desktop playlist cards use a single horizontal row");
            Require(scroll.HorizontalScrollBarVisibility == Avalonia.Controls.Primitives.ScrollBarVisibility.Auto &&
                    scroll.Extent.Width > scroll.Viewport.Width,
                "Desktop Library gallery can scroll horizontally");
            VisualHarness.Capture(window, directory, "library-profile-library-before-scroll-1360");

            ScrollHorizontallyToEnd(window, scroll);
            var lastCard = gallery.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.IsEffectivelyVisible
                    && button.DataContext is CollectionViewModel collection
                    && collection.Title == "Desktop parity playlist 20");
            var lastCardPosition = lastCard.TranslatePoint(default, scroll)!.Value;
            Require(lastCardPosition.X >= 0 && lastCardPosition.X + lastCard.Bounds.Width <= scroll.Viewport.Width + 2,
                "The twentieth desktop playlist is reachable at the end of the horizontal gallery");
            Close(window, view);
        }

        static void CheckTabletLibraryGrid(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1024, 700);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            AddPlaylists(fixture.ViewModel.Library.Playlists, 8, "Tablet parity playlist", longTitles: false);
            VisualHarness.Navigate(view, 1024, "Library");
            VisualHarness.Pump(window);

            var page = Page<LibraryPage>(view);
            var shortcuts = page.FindControl<UniformWrapPanel>("MobileShortcuts")!;
            var gallery = page.FindControl<ItemsControl>("PlaylistGallery")!;
            var cards = gallery.GetVisualDescendants().OfType<Button>()
                .Where(button => button.DataContext is CollectionViewModel).ToArray();

            var shortcutColumns = shortcuts.Children.Select(child => child.Bounds.X).Distinct().Count();
            Require(shortcuts.IsVisible && shortcutColumns >= 3,
                "Tablet Library shortcuts expand to fit at least three columns");
            var contentWidth = page.FindControl<StackPanel>("PageContent")!.Bounds.Width;
            var expectedColumns = Math.Max(1, (int)Math.Floor((contentWidth + 16) / 216));
            Require(gallery.ItemsPanelRoot is UniformWrapPanel,
                "Tablet playlist cards flow into responsive rows");
            var firstCardY = cards[0].TranslatePoint(default, gallery).GetValueOrDefault().Y;
            var firstRowCount = cards.Count(card =>
                Math.Abs(card.TranslatePoint(default, gallery).GetValueOrDefault().Y - firstCardY) < 1);
            Require(firstRowCount == expectedColumns,
                "Tablet playlist rows fill the available width with the expected column count");
            Require(cards.Length >= 8 && cards.All(card => card.Bounds.Width >= 200),
                "Tablet Library cards use the grid column widths");

            foreach (var card in cards)
            {
                var cover = card.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("library-gallery-cover"));
                Require(Math.Abs(cover.Bounds.Width - cover.Bounds.Height) < 1 &&
                        Math.Abs(card.Bounds.Height - cover.Bounds.Height - 97) < 3,
                    "Tablet Library cards size their square cover and text area from content");
            }

            VisualHarness.Capture(window, directory, "library-profile-library-tablet-1024");
            Close(window, view);
        }

        static void CheckTabletProfileGrid(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1024, 844);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.Profile.ProfileUser != null);
            StartPlayer(fixture.ViewModel);
            AddPlaylists(fixture.Profile.ProfilePlaylists, 8, "Tablet profile playlist", longTitles: true);
            AddAlbums(fixture.Profile.ProfileAlbums, 8, "Tablet profile album");
            VisualHarness.Pump(window);

            var page = Page<UserProfilePage>(view);
            var playlistGallery = page.FindControl<ItemsControl>("PlaylistsGallery")!;
            var albumGallery = page.FindControl<ItemsControl>("AlbumsGallery")!;
            var playlistCards = CollectionCards(playlistGallery);
            var albumCards = CollectionCards(albumGallery);
            var availableWidth = page.FindControl<StackPanel>("PageContent")!.Bounds.Width;
            var expectedColumns = Math.Max(1, (int)Math.Floor((availableWidth + 16) / 236));

            Require(playlistGallery.ItemsPanelRoot is AdaptiveGridPanel && albumGallery.ItemsPanelRoot is AdaptiveGridPanel,
                "Tablet profile collections flow into responsive rows");
            Require(playlistCards.Any(card => ((CollectionViewModel)card.DataContext!).Title
                                                  .StartsWith("Tablet profile playlist 8", StringComparison.Ordinal)) &&
                    albumCards.Any(card => ((CollectionViewModel)card.DataContext!).Title == "Tablet profile album 8"),
                "Tablet profile renders the full playlist and album fixtures");
            foreach (var card in playlistCards.Concat(albumCards))
            {
                var cover = card.GetVisualDescendants().OfType<Border>()
                    .Single(border => border.Classes.Contains("profile-card-cover"));
                Require(card.Bounds.Height == 88 && cover.Bounds.Width == 64 && cover.Bounds.Height == 64,
                    "Tablet profile cards use 88px rows and 64px covers");
            }

            VerifyProfileTitleFits(playlistCards.Single(button =>
                ((CollectionViewModel)button.DataContext!).Title
                    .StartsWith("Tablet profile playlist 8", StringComparison.Ordinal)));
            var firstCardY = playlistCards[0].TranslatePoint(default, playlistGallery).GetValueOrDefault().Y;
            var firstRowCount = playlistCards.Count(card =>
                Math.Abs(card.TranslatePoint(default, playlistGallery).GetValueOrDefault().Y - firstCardY) < 1);
            Require(firstRowCount == expectedColumns,
                "Tablet profile playlist row fills the available width with the expected column count");

            VisualHarness.Capture(window, directory, "library-profile-profile-tablet-1024");
            Close(window, view);
        }

        static void CheckPhoneProfileLayout(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            fixture.PrepareProfile();
            var view = new MainView(fixture.Composition);
            var window = Show(view, 390, 520);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None)
                .CompleteSynchronously();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.Profile.ProfileUser != null);
            StartPlayer(fixture.ViewModel);
            AddPlaylists(fixture.Profile.ProfilePlaylists, 8, "Phone profile playlist", longTitles: true);
            AddAlbums(fixture.Profile.ProfileAlbums, 8, "Phone profile album");
            VisualHarness.Pump(window);

            var page = Page<UserProfilePage>(view);
            var playlistGrid = page.FindControl<ItemsControl>("PlaylistsGallery")!.ItemsPanelRoot;
            var playlistCards = CollectionCards(page.FindControl<ItemsControl>("PlaylistsGallery")!);
            Require(playlistGrid is StackPanel && playlistCards.Length >= 8,
                "Phone profile remains a single-column collection list");
            var firstCard = playlistCards[0];
            var cover = firstCard.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("profile-card-cover"));
            Require(firstCard.Bounds.Height == 72 && cover.Bounds.Width == 48 && cover.Bounds.Height == 48,
                "Phone profile retains 72px rows and 48px covers");
            VerifyProfileTitleFits(playlistCards.Single(button =>
                ((CollectionViewModel)button.DataContext!).Title
                    .StartsWith("Phone profile playlist 8", StringComparison.Ordinal)));
            VisualHarness.Capture(window, directory, "library-profile-profile-phone-390");
            Close(window, view);
        }

        static void CheckPhoneLibraryGrid(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 390, 520);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Library.Playlists.Count > 0);
            StartPlayer(fixture.ViewModel);
            AddPlaylists(fixture.ViewModel.Library.Playlists, 8, "Phone parity playlist", longTitles: false);
            VisualHarness.Navigate(view, 390, "Library");
            VisualHarness.Pump(window);

            var page = Page<LibraryPage>(view);
            var gallery = page.FindControl<ItemsControl>("PlaylistGallery")!;
            var cards = CollectionCards(gallery);
            var firstY = cards[0].TranslatePoint(default, gallery).GetValueOrDefault().Y;
            var firstRow = cards.Where(card =>
                Math.Abs(card.TranslatePoint(default, gallery).GetValueOrDefault().Y - firstY) < 1).ToArray();
            Require(firstRow.Length == 2,
                "Phone Library retains two playlist cards per row");

            var lastCard = cards.Single(button =>
                ((CollectionViewModel)button.DataContext!).Title == "Phone parity playlist 8");
            var scroll = page.FindControl<ScrollViewer>("LibraryScroll")!;
            var wheelPoint = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0;
                 attempt < 80 && scroll.Offset.Y < scroll.Extent.Height - scroll.Viewport.Height - 1;
                 attempt++)
            {
                window.MouseWheel(wheelPoint, new Vector(0, -480), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            var lastPosition = lastCard.TranslatePoint(default, scroll)!.Value;
            Require(lastPosition.Y >= 0 && lastPosition.Y + lastCard.Bounds.Height <= scroll.Viewport.Height + 2,
                "The last phone playlist card is reachable by vertical scrolling");
            VisualHarness.Capture(window, directory, "library-profile-library-phone-390");
            Close(window, view);
        }

        static void ScrollHorizontallyToEnd(Window window, ScrollViewer scroll)
        {
            var point = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0;
                 attempt < 80 && scroll.Offset.X < scroll.Extent.Width - scroll.Viewport.Width - 1;
                 attempt++)
            {
                window.MouseWheel(point, new Vector(-480, 0), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            Require(scroll.Offset.X >= scroll.Extent.Width - scroll.Viewport.Width - 1,
                "Horizontal wheel reaches the end of the desktop playlist gallery");
        }

        static Button[] CollectionCards(ItemsControl gallery) => gallery.GetVisualDescendants().OfType<Button>()
            .Where(button => button.DataContext is CollectionViewModel).ToArray();

        static void AddPlaylists(System.Collections.ObjectModel.ObservableCollection<CollectionViewModel> target,
            int count, string prefix, bool longTitles)
        {
            for (var index = 1; index <= count; index++)
            {
                var title = $"{prefix} {index}" + (longTitles ? " " + new string('W', 200) : string.Empty);
                var now = TimeProvider.System.GetUtcNow().UtcDateTime;
                var playlist = new Playlist(Guid.NewGuid(), title, null, null, null, null, PlaylistVisibility.Public, now, now,
                    Array.Empty<Guid>());
                target.Add(new CollectionViewModel(
                    title,
                    null,
                    0,
                    new InertViewModelActions(),
                    playlist: playlist,
                    album: null,
                    mix: null,
                    cover: null,
                    artistName: null));
            }
        }

        static void AddAlbums(System.Collections.ObjectModel.ObservableCollection<CollectionViewModel> target,
            int count, string prefix)
        {
            for (var index = 1; index <= count; index++)
            {
                var title = $"{prefix} {index}";
                var now = TimeProvider.System.GetUtcNow().UtcDateTime;
                var album = new Album(Guid.NewGuid(), title, null, null, "layout-sample", 0,
                    null, null, null, now, now, Array.Empty<Guid>());
                target.Add(new CollectionViewModel(
                    title,
                    null,
                    0,
                    new InertViewModelActions(),
                    album: album,
                    playlist: null,
                    mix: null,
                    cover: null,
                    artistName: null));
            }
        }

        static void VerifyProfileTitleFits(Button card)
        {
            var details = card.GetVisualDescendants().OfType<StackPanel>()
                .Single(panel => panel.Classes.Contains("profile-card-details"));
            var title = details.GetVisualDescendants().OfType<TextBlock>().First();
            var titlePosition = title.TranslatePoint(default, card)!.Value;
            Require(details.Bounds.Width > 0 && titlePosition.X + title.Bounds.Width <= card.Bounds.Width + 1,
                "Long profile collection titles remain clipped within their card details area");
        }

        static void StartPlayer(MusifyViewModel viewModel)
        {
            var track = viewModel.Library.MyTracks.FirstOrDefault(candidate => candidate.CanPlay)
                ?? throw new InvalidOperationException("The filled fixture has no playable track.");
            track.PlayCommand.ExecuteAsync(null).CompleteSynchronously();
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
            VisualHarness.Pump(window);
            return window;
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

            throw new TimeoutException("Library/Profile parity fixture did not become ready.");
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
