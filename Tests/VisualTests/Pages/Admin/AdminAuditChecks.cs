using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Pages.Admin.Overview;
using Musify.Native.Pages.Admin.Playlists;
using Musify.Native.Pages.Admin.Songs;
using Musify.Native.Shared.Components.Icons;
using Musify.Native.Shared.Components.Inputs;
using Musify.Native.Shared.Components.Navigation;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Admin
{
    // The administration area: navigation for administrators only, every list page, and the edit dialogs.
    static class AdminAuditChecks
    {
        public static void Run(string directory)
        {
            CheckHiddenFromListeners();
            foreach (var (width, height) in new ViewportSize[]
                         { new ViewportSize(1360, 900), new ViewportSize(1200, 900), new ViewportSize(1025, 760),
                             new ViewportSize(768, 844), new ViewportSize(390, 844) })
                CheckAdministrationPages(directory, width, height);
            Console.WriteLine("PASS: Administration navigation, overview, lists, search, owner filter and edit dialogs.");
        }

        static void CheckHiddenFromListeners()
        {
            using var fixture = new VisualFixture(VisualState.Filled, isAdministrator: false);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1360, 900);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);

            var sideBar = view.FindControl<SideBar>("DesktopNavigation")!;
            Require(!AdminButtons(sideBar).Any(button => button.IsEffectivelyVisible),
                "Listeners do not see the administration links");
            Require(!fixture.Composition.NavigationService.Navigate(NativeRoute.AdminOverview, recordHistory: true),
                "Listeners cannot open an administration page");
            Close(window, view);
        }

        static void CheckAdministrationPages(string directory, int width, int height)
        {
            using var fixture = new VisualFixture(VisualState.Filled, isAdministrator: true);
            var view = new MainView(fixture.Composition);
            var window = Show(view, width, height);
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading);
            var compact = width <= 1024;

            if (compact)
            {
                // The bottom "Admin" item opens the administration overview for administrators, as in the web.
                var bottom = view.FindControl<BottomNavigation>("NavigationBar")!;
                PageInteractionChecks.Click(window, bottom.FindControl<Button>("AdminNavigation")!);
                Require(bottom.FindControl<Grid>("AdminItems")!.IsVisible, "Administration pages switch the bottom bar");
            }
            else
            {
                var sideBar = view.FindControl<SideBar>("DesktopNavigation")!;
                var entry = AdminButtons(sideBar).Single(button => button.IsEffectivelyVisible);
                PageInteractionChecks.Click(window, entry);
                Require(AdminButtons(sideBar).Count(button => button.IsEffectivelyVisible) == 6,
                    "Administration pages list the six administration links");
            }

            var overview = Page<AdminOverviewPage>(view);
            Wait(window, () => fixture.ViewModel.Admin.Overview.IsReady);
            Require(fixture.ViewModel.Admin.Overview.SongsText == "1,284", "Overview shows the catalog totals");
            Require(fixture.ViewModel.Admin.Overview.RecentActivity.Count == 3, "Overview lists the three recent changes");
            var topBar = view.FindControl<TopBar>("TopBar")!;
            Require(!topBar.FindControl<Border>("SearchSurface")!.IsEffectivelyVisible,
                "Administration pages hide the search, as in the web");
            Require(compact == topBar.FindControl<Grid>("AdminCompactPanel")!.IsEffectivelyVisible,
                "Compact administration pages show their title bar instead of the search");
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-overview-{width}");
            Require(overview.IsEffectivelyVisible, "Overview stays open");

            Open(fixture, NativeRoute.AdminSongs);
            var songs = fixture.ViewModel.Admin.Songs;
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 6);
            Wait(window, () => songs.Owner.Options.Any(option => option.Value != null));
            Wait(window, () => songs.Genre.Options.Count > 1);
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-songs-{width}");

            songs.SearchText = "luz";
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 1);
            songs.SearchText = string.Empty;
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 6);

            var page = Page<AdminSongsPage>(view);
            var ownerFilter = page.FindControl<SearchableDropdown>("OwnerFilter")!;
            Require(!songs.Owner.Options.Any(option => option.Label == "All owners"),
                "The owner filter lists accounts only, without an All owners option");
            ChooseOwner(window, ownerFilter, "Leo Park");
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 2);
            Require(ownerFilter.IsOpen, "Choosing an owner keeps the multi-select menu open");
            ChooseOwner(window, ownerFilter, "Ava Chen");
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 3);
            Require(songs.Owner.DisplayText == "Leo Park, Ava Chen", "The trigger lists the chosen owners with commas");
            Settle(window);
            CheckDropdownMenu(ownerFilter, width);
            VisualHarness.Capture(window, directory, $"native-admin-songs-owners-{width}");
            ChooseOwner(window, ownerFilter, "Leo Park");
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 1);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Wait(window, () => !ownerFilter.IsOpen);

            songs.Genre.SearchText = "amb";
            Require(songs.Genre.Options.Skip(1).All(option => option.Label.Contains("Amb", StringComparison.Ordinal)),
                "The genre search keeps the matching genres");
            songs.Genre.ChooseCommand.Execute(songs.Genre.Options.Single(option => option.Value == "Ambient"));
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 1);
            songs.ChooseStatusCommand.Execute(songs.StatusOptions.Single(option => option.Label == "Draft"));
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 0);
            songs.ChooseStatusCommand.Execute(songs.StatusOptions[0]);
            songs.Genre.ChooseCommand.Execute(songs.Genre.Options[0]);
            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Label == "Ava Chen"));
            songs.Owner.ChooseCommand.Execute(songs.Owner.Options.Single(option => option.Label == "Leo Park"));
            Wait(window, () => !songs.IsLoading && songs.Items.Count == 2);
            var edit = page.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.Command == songs.EditCommand);
            PageInteractionChecks.Click(window, edit);
            var host = view.FindControl<ContentControl>("AdminEditorHost")!;
            Require(host.IsVisible && host.Content is AdminSongEditorDialog, "Edit opens the song editor over the window");
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-song-editor-{width}");
            songs.CloseEditorCommand.Execute(null);
            Pump(window);
            Require(!host.IsVisible, "Closing the editor removes the dialog");

            // Deleting asks for a recorded reason in a confirmation over the whole window, as in the web.
            var delete = page.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.Command == songs.RequestDeleteCommand);
            PageInteractionChecks.Click(window, delete);
            var modalHost = view.FindControl<ContentControl>("AdminModalHost")!;
            Require(modalHost.IsVisible && modalHost.Content is AdminDeleteConfirmation && songs.Deletion != null,
                "Delete asks for confirmation over the window");
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-delete-confirmation-{width}");
            songs.CancelDeleteCommand.Execute(null);
            Pump(window);
            Require(!modalHost.IsVisible && songs.Items.Count == 2, "Cancelling the confirmation keeps the song");

            Open(fixture, NativeRoute.AdminPlaylists);
            var playlists = fixture.ViewModel.Admin.Playlists;
            Wait(window, () => !playlists.IsLoading && playlists.Items.Count == 4);
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-playlists-{width}");
            playlists.EditCommand.Execute(playlists.Items[0]);
            Wait(window, () => playlists.Editor?.Songs.HasSongs == true);
            Require(host.Content is AdminPlaylistEditorDialog && playlists.Editor?.Songs.Songs.Count == 3,
                "The playlist editor loads the songs of the playlist");
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-playlist-editor-{width}");
            playlists.CloseEditorCommand.Execute(null);
            Pump(window);

            Open(fixture, NativeRoute.AdminAlbums);
            var albums = fixture.ViewModel.Admin.Albums;
            Wait(window, () => !albums.IsLoading && albums.Items.Count == 3);
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-albums-{width}");

            Open(fixture, NativeRoute.AdminUsers);
            var users = fixture.ViewModel.Admin.Users;
            Wait(window, () => !users.IsLoading && users.Items.Count == 4);
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-users-{width}");

            Open(fixture, NativeRoute.AdminActivity);
            var activity = fixture.ViewModel.Admin.Activity;
            Wait(window, () => !activity.IsLoading && activity.Items.Count == 4);
            Settle(window);
            VisualHarness.Capture(window, directory, $"native-admin-activity-{width}");

            Close(window, view);
            Console.WriteLine($"PASS: Administration pages at {width}x{height}.");
        }

        static IEnumerable<Button> AdminButtons(Control root) =>
            root.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Tag is NativeRoute route && route.IsAdministration());

        static void Open(VisualFixture fixture, NativeRoute route) =>
            Require(fixture.Composition.NavigationService.Navigate(route, recordHistory: true), $"{route} opens");

        static T Page<T>(MainView view) where T : Control =>
            view.FindControl<ContentControl>("PageHost")!.Content is T page
                ? page
                : throw new InvalidOperationException($"Expected {typeof(T).Name}.");

        static Window Show(MainView view, int width, int height)
        {
            Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = height, Content = view };
            window.Show();
            Pump(window);
            return window;
        }

        static void Close(Window window, MainView view)
        {
            window.Close();
            view.DisposeAsync().CompleteSynchronously();
            Dispatcher.UIThread.RunJobs();
        }

        // Moves the pointer off the window first, so captures show no hover state or tooltip.
        static void Settle(Window window)
        {
            window.MouseMove(new Avalonia.Point(-10, -10), Avalonia.Input.RawInputModifiers.None);
            var started = Environment.TickCount64;
            while (Environment.TickCount64 - started < 200)
            {
                Pump(window);
                Thread.Sleep(10);
            }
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
            }
            while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("The administration fixture did not become ready.");
        }

        static void Pump(Window window) => VisualHarness.Pump(window);

        // Opens the owner menu when needed and clicks one account in it, as a pointer user would.
        static void ChooseOwner(Window window, SearchableDropdown filter, string name)
        {
            if (!filter.IsOpen)
            {
                PageInteractionChecks.Click(window, filter.FindControl<Button>("Trigger")!);
                Wait(window, () => filter.IsOpen && OptionButtons(filter).Any(button => button.Bounds.Height > 0));
            }

            var option = OptionButtons(filter).First(button => AutomationProperties.GetName(button) == name);
            var root = TopLevel.GetTopLevel(option) ?? window;
            var point = option.TranslatePoint(new Point(option.Bounds.Width / 2, option.Bounds.Height / 2), root)!.Value;
            root.MouseMove(point, RawInputModifiers.None);
            root.MouseDown(point, MouseButton.Left);
            root.MouseUp(point, MouseButton.Left);
            Pump(window);
        }

        // The WebApp menu: a search field the height of an option, a 16 px icon, and chosen rows on the raised background.
        static void CheckDropdownMenu(SearchableDropdown filter, int width)
        {
            var search = filter.FindControl<Border>("SearchBox")!;
            var options = OptionButtons(filter).ToArray();
            var icon = search.GetVisualDescendants().OfType<MusifyIcon>().Single();
            Require(Math.Abs(search.Bounds.Height - options[0].Bounds.Height) < 0.5 && search.Bounds.Height == 40,
                $"The menu search is as tall as an option at {width} px");
            Require(icon.Size == 16, "The menu search icon is 16 px");
            Require(Math.Abs(search.Bounds.Width - options[0].Bounds.Width) < 0.5, "The menu search is as wide as an option");

            var raised = ColorOf(filter, "Musify.Brush.Background.Raised");
            foreach (var option in options.Where(button => button.Classes.Contains("selected")))
            {
                var presenter = option.GetVisualDescendants().OfType<ContentPresenter>().First();
                Require(presenter.Background is ISolidColorBrush brush && brush.Color == raised,
                    $"The chosen option {AutomationProperties.GetName(option)} keeps the raised background");
            }

            Require(options.Count(button => button.Classes.Contains("selected")) == 2, "Both chosen owners are highlighted");
        }

        static Color ColorOf(Control control, string key) =>
            control.TryFindResource(key, control.ActualThemeVariant, out var value) && value is ISolidColorBrush brush
                ? brush.Color
                : throw new InvalidOperationException($"Missing brush {key}.");

        static IEnumerable<Button> OptionButtons(SearchableDropdown filter) =>
            filter.FindControl<ItemsControl>("OptionList")!.GetVisualDescendants().OfType<Button>();

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
