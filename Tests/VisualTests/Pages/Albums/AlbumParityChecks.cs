using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Albums;
using Musify.Native.Pages.Editors;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Albums
{
    static class AlbumParityChecks
    {
        public static void Run(string directory)
        {
            foreach (var width in new[] { 1360, 1025, 768, 390 })
            {
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new Window { Width = width, Height = 844, Content = view };
                window.Show();
                Wait(window, () => !fixture.ViewModel.IsBusy && fixture.ViewModel.Library.MyTracks.Count > 0);

                for (var index = 1; index <= 8; index++)
                {
                    fixture.ViewModel.Library.Albums.Add(CreateAlbumCollection($"Parity album {index}", $"Artist {index}"));
                }

                PageInteractionChecks.Navigate(window, view, width, "Albums");
                VisualHarness.Pump(window);
                var page = Page<AlbumsPage>(view);
                var scroll = page.FindControl<ScrollViewer>("AlbumScroll")!;

                if (width > 600)
                {
                    CheckDesktopGallery(window, page, scroll);
                    if (width == 1360 || width == 768)
                    {
                        PageInteractionChecks.Click(window, page.FindControl<Button>("DesktopCreateCard")!);
                        Require(Page<AlbumEditorPage>(view) != null, "Desktop create tile opens the album editor");
                        var editor = Page<AlbumEditorPage>(view);
                        if (width == 768)
                            CheckTabletEditor(editor);

                        var cancel = editor.GetVisualDescendants().OfType<Button>()
                            .Single(button => button.IsEffectivelyVisible && button.Content as string == "Cancel");
                        if (width == 768)
                            cancel.BringIntoView();

                        VisualHarness.Pump(window);
                        PageInteractionChecks.Click(window, cancel);
                        Require(Page<AlbumsPage>(view) != null, "Cancel returns from the album editor");
                    }
                }
                else
                {
                    CheckMobileGallery(window, page, scroll);
                }

                VisualHarness.Capture(window, directory, $"native-album-parity-{width}x844");
                window.Close();
                view.DisposeAsync().CompleteSynchronously();
            }
        }

        static void CheckTabletEditor(AlbumEditorPage editor)
        {
            var cover = editor.FindControl<Button>("DesktopCoverButton")!;
            var available = editor.FindControl<ItemsControl>("AvailableSongs")!;
            var added = editor.FindControl<ItemsControl>("AddedSongs")!;
            var availablePosition = available.TranslatePoint(default, editor)!.Value;
            var addedPosition = added.TranslatePoint(default, editor)!.Value;

            Require(cover.Bounds.Width == 178 && cover.Bounds.Height == 178, "Tablet cover is 178 pixels square");
            Require(availablePosition.X == addedPosition.X && addedPosition.Y > availablePosition.Y,
                "Tablet song lists stack vertically");
        }

        static void CheckDesktopGallery(Window window, AlbumsPage page, ScrollViewer scroll)
        {
            var desktopCreateCard = page.FindControl<Button>("DesktopCreateCard");
            Require(desktopCreateCard != null && desktopCreateCard.Bounds.Width == 205
                && desktopCreateCard.Bounds.Height >= 282,
                "Desktop create tile is 205 by at least 282 pixels");
            var createCover = page.FindControl<Button>("DesktopCreateCard")!.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("library-gallery-cover"));
            Require(createCover.Bounds.Width == 185 && createCover.Bounds.Height == 185,
                "Desktop create tile cover is 185 square");

            // The gallery virtualizes its cards, so the last one is looked up after scrolling to it.
            var gallery = page.FindControl<ItemsControl>("AlbumGallery")!;
            Require(gallery.ItemCount == 8, "Desktop gallery renders all eight albums");
            Require(scroll.Extent.Width > scroll.Viewport.Width,
                "Desktop album gallery exposes horizontal scrolling for all cards");

            var wheelPoint = scroll.TranslatePoint(
                new Point(scroll.Viewport.Width / 2, scroll.Viewport.Height / 2),
                window)!.Value;
            for (var attempt = 0;
                 attempt < 40 && scroll.Offset.X < scroll.Extent.Width - scroll.Viewport.Width - 1;
                 attempt++)
            {
                window.MouseWheel(wheelPoint, new Vector(-480, 0), RawInputModifiers.None);
                VisualHarness.Pump(window);
            }

            Require(scroll.Offset.X >= scroll.Extent.Width - scroll.Viewport.Width - 1,
                "Horizontal wheel reaches the last desktop album card");
            var lastCard = FindAlbumCard(gallery, "Parity album 8");
            Require(lastCard.Bounds.Width == 205 && lastCard.Bounds.Height >= 282,
                "Desktop album card keeps the WebApp card dimensions");
            var titleAndArtist = lastCard.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Require(titleAndArtist.Any(text => text.Text == "Parity album 8") &&
                    titleAndArtist.Any(text => text.Text == "Artist 8"),
                "Desktop album card shows its title and artist");
            var lastCardPosition = lastCard.TranslatePoint(default, scroll)!.Value;
            Require(lastCardPosition.X >= 0 && lastCardPosition.X + lastCard.Bounds.Width <= scroll.Viewport.Width + 2,
                "Last desktop album card is fully reachable after horizontal scrolling");
        }

        static void CheckMobileGallery(Window window, AlbumsPage page, ScrollViewer scroll)
        {
            var gallery = page.FindControl<ItemsControl>("MobileAlbumGallery")!;
            Require(gallery.ItemCount == 8, "Mobile gallery renders all eight albums");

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

            Require(scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 1,
                "Vertical wheel reaches the last mobile album row");
            var lastCard = FindAlbumCard(gallery, "Parity album 8");
            Require(lastCard.Bounds.Height == 88, "Mobile album row is 88 pixels tall");
            var cover = lastCard.GetVisualDescendants().OfType<Border>()
                .Single(border => border.Classes.Contains("mobile-album-cover"));
            Require(cover.Bounds.Width == 64 && cover.Bounds.Height == 64,
                "Mobile album cover is 64 square");
            var titleAndCount = lastCard.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Require(titleAndCount.Any(text => text.Text == "Parity album 8") &&
                    titleAndCount.Any(text => text.Text == "0 songs"),
                "Mobile album row shows its title and song count");
            var lastCardPosition = lastCard.TranslatePoint(default, scroll)!.Value;
            Require(lastCardPosition.Y >= 0 && lastCardPosition.Y + lastCard.Bounds.Height <= scroll.Viewport.Height + 2,
                "Last mobile album row is fully reachable after vertical scrolling");
        }

        static Button FindAlbumCard(ItemsControl gallery, string title) =>
            gallery.GetVisualDescendants()
                .OfType<Button>()
                .Single(button => button.IsEffectivelyVisible
                    && button.DataContext is CollectionViewModel collection
                    && collection.Title == title);

        static CollectionViewModel CreateAlbumCollection(string title, string artist)
        {
            var now = TimeProvider.System.GetUtcNow().UtcDateTime;
            var album = new Album(Guid.NewGuid(), title, null, null, "layout-sample", 0,
                null, null, null, now, now, Array.Empty<Guid>());
            return new CollectionViewModel(title, null, 0, new InertViewModelActions(),
                album: album, artistName: artist, playlist: null, mix: null, cover: null);
        }

        static T Page<T>(MainView view) where T : Control =>
            view.FindControl<ContentControl>("PageHost")!.Content is T page
                ? page
                : throw new InvalidOperationException($"Expected {typeof(T).Name} in the page host.");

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

            throw new TimeoutException("Album parity fixture did not become ready.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
