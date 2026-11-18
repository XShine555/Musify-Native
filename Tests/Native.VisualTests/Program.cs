using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;
using Native.Core.ViewModels;
using Native.Core.Services.Navigation;
using NativeApplication = Native.App.App;

namespace Native.Tests.Visual;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var workspaceRoot = FindNativeRoot();
        var outputDirectory = Path.GetFullPath(args.FirstOrDefault() ??
            Path.Combine(workspaceRoot.Parent!.FullName, ".artifacts", "native-parity"));
        Directory.CreateDirectory(outputDirectory);

        AppBuilder.Configure<NativeApplication>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false, ShouldRenderOnUIThread = true })
            .SetupWithoutStarting();

        Task.Run(WindowsDpapiSessionStoreChecks.RunAsync).GetAwaiter().GetResult();
        CompositionDialogChecks.Run();

        if (args.Length >= 2 && args[1] == "text-colors")
        {
            TextColorParityChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "text-raster")
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = Show(view, 1360);
            WaitUntilIdle(fixture.ViewModel);
            Navigate(view, 1360, "Explore");
            Capture(window, outputDirectory, "text-default");
            Avalonia.Media.TextOptions.SetTextRenderingMode(window, Avalonia.Media.TextRenderingMode.Antialias);
            Capture(window, outputDirectory, "text-antialias");
            Close(window, view);
            return 0;
        }

        if (args.Length >= 2 && args[1] == "interactions")
        {
            InteractionChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "window")
        {
            DesktopWindowChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "icons")
        {
            IconRenderChecks.Run(outputDirectory, workspaceRoot.FullName);
            return 0;
        }
        if (args.Length >= 3 && args[1] == "scroll-extent")
        {
            ScrollExtentChecks.Run(Enum.Parse<VisualState>(args[2], ignoreCase: true));
            return 0;
        }
        if (args.Length >= 2 && args[1] == "compact-hover")
        {
            CompactHoverChecks.Run();
            return 0;
        }
        if (args.Length >= 2 && args[1] == "progress-track")
        {
            ProgressTrackChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "now-playing")
        {
            NowPlayingChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "pages")
        {
            PageInteractionChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "editors")
        {
            EditorAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "lists")
        {
            ListAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "catalog")
        {
            CatalogAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "album-parity")
        {
            AlbumParityChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "album-context")
        {
            AlbumContextChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "library-profile")
        {
            LibraryProfileParityChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "music-geometry")
        {
            MusicGeometryChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "states")
        {
            StateAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "profile")
        {
            ProfileAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "collections")
        {
            CollectionAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "upload")
        {
            UploadAuditChecks.Run(outputDirectory);
            return 0;
        }
        if (args.Length >= 2 && args[1] == "live")
        {
            LivePageReplay.Run(Path.Combine(workspaceRoot.FullName, ".artifacts", "page-audit", "api-snapshot.json"), outputDirectory);
            return 0;
        }

        if (args.Length >= 3)
        {
            var width = int.Parse(args[1]);
            var state = Enum.Parse<VisualState>(args[2], ignoreCase: true);
            if (state == VisualState.Filled)
                CaptureFilledRoutes(width, outputDirectory);
            else
                CaptureState(width, state, outputDirectory);
            return 0;
        }

        foreach (var width in new[] { 390, 768, 1025, 1200, 1360 })
        {
            CaptureState(width, VisualState.Anonymous, outputDirectory);
            CaptureState(width, VisualState.Empty, outputDirectory);
            CaptureFilledRoutes(width, outputDirectory);
        }

        Console.WriteLine($"Rendered Native parity captures to {outputDirectory}");
        return 0;
    }

    private static void CaptureState(int width, VisualState state, string outputDirectory)
    {
        using var fixture = new VisualFixture(state);
        var view = new MainView(fixture.Composition);
        var window = Show(view, width);
        WaitUntilIdle(fixture.ViewModel);
        Capture(window, outputDirectory, $"native-{state.ToString().ToLowerInvariant()}-{width}");
        Close(window, view);
    }

    private static void CaptureFilledRoutes(int width, string outputDirectory)
    {
        using var fixture = new VisualFixture(VisualState.Filled);
        var view = new MainView(fixture.Composition);
        var window = Show(view, width);
        WaitUntilIdle(fixture.ViewModel);
        StartReferencePlayback(fixture.ViewModel);
        Capture(window, outputDirectory, $"native-home-{width}");

        Navigate(view, width, "Explore");
        Capture(window, outputDirectory, $"native-explore-{width}");
        Navigate(view, width, "Library");
        Capture(window, outputDirectory, $"native-library-{width}");
        fixture.ViewModel.Library.Playlists[0].OpenCommand.ExecuteAsync().GetAwaiter().GetResult();
        var collectionHost = view.FindControl<ContentControl>("PageHost")!;
        if (collectionHost.Content is not Native.Features.Collections.CollectionDetailPage ||
            !view.FindControl<Border>("Workspace")!.IsVisible || !view.FindControl<TopBar>("TopBar")!.IsVisible)
        {
            throw new InvalidOperationException($"Collection route did not render. Route={fixture.Composition.NavigationService.CurrentRoute}, Page={collectionHost.Content?.GetType().Name}, Workspace={view.FindControl<Border>("Workspace")!.IsVisible}, TopBar={view.FindControl<TopBar>("TopBar")!.IsVisible}.");
        }
        Capture(window, outputDirectory, $"native-collection-{width}");
        if (width <= 1024)
            VerifyListViewport(view, "CollectionScroll", 0);
        fixture.ViewModel.Library.Editor.CreatePlaylistCommand.Execute(null);
        if (view.FindControl<ContentControl>("DialogHost")!.Content is not Native.Features.Editors.PlaylistEditorPage)
            throw new InvalidOperationException("PlaylistEditor route did not attach its dialog page.");
        Capture(window, outputDirectory, $"native-playlist-editor-{width}");
        fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
        if (view.FindControl<ContentControl>("DialogHost")!.IsVisible)
            throw new InvalidOperationException("The playlist dialog did not close.");
        Navigate(view, width, "Favorites");
        Capture(window, outputDirectory, $"native-favorites-{width}");
        if (width <= 1024)
        {
            VerifyListViewport(view, "MobileTracksScroll", 24);
            var favorites = (Native.Features.Favorites.FavoritesPage)view.FindControl<ContentControl>("PageHost")!.Content!;
            var tracks = fixture.ViewModel.Favorites.DisplayedTracks.ToArray();
            while (fixture.ViewModel.Favorites.DisplayedTracks.Count > 1)
                fixture.ViewModel.Favorites.DisplayedTracks.RemoveAt(1);
            window.UpdateLayout();
            VerifyListViewport(view, "MobileTracksScroll", 24);
            foreach (var track in tracks.Skip(1))
                fixture.ViewModel.Favorites.DisplayedTracks.Add(track);
            window.UpdateLayout();
            var scroll = favorites.FindControl<ScrollViewer>("MobileTracksScroll")!;
            scroll.ScrollToEnd();
            Dispatcher.UIThread.RunJobs();
            if (scroll.Extent.Height > scroll.Viewport.Height && scroll.Offset.Y <= 0)
                throw new InvalidOperationException("The last favorite cannot be reached by scrolling.");
            scroll.ScrollToHome();
        }
        Navigate(view, width, "Music");
        Capture(window, outputDirectory, $"native-music-{width}");
        fixture.ViewModel.Library.Editor.EditTrackCommand.Execute(fixture.ViewModel.Library.MyTracks[0]);
        Capture(window, outputDirectory, $"native-track-editor-{width}");
        if (width == 390)
        {
            var editor = (Native.Features.Editors.TrackEditorPage)view.FindControl<ContentControl>("TrackEditorHost")!.Content!;
            editor.FindControl<TextBox>("MobileTitleInput")!.Text = "Unsaved mobile title";
            editor.SetResponsiveMode(false);
            if (editor.FindControl<TextBox>("DesktopTitleInput")!.Text != "Unsaved mobile title")
                throw new InvalidOperationException("Changing editor layout lost the unsaved title.");
            editor.FindControl<TextBox>("DesktopTitleInput")!.Text = "Unsaved desktop title";
            editor.SetResponsiveMode(true);
            if (editor.FindControl<TextBox>("MobileTitleInput")!.Text != "Unsaved desktop title")
                throw new InvalidOperationException("Returning to the compact editor lost the unsaved title.");
        }
        fixture.ViewModel.Library.Editor.CancelEditorCommand.Execute(null);
        fixture.ViewModel.Library.Editor.UploadCommand.Execute(null);
        WaitUntilIdle(fixture.ViewModel);
        Capture(window, outputDirectory, $"native-upload-{width}");
        var uploadPage = (Native.Features.Editors.UploadPage)view.FindControl<ContentControl>("PageHost")!.Content!;
        foreach (var title in new[] { "Midnight City", "Space Song", "Sunset Lover" })
        {
            var draft = uploadPage.Batch!.Add(new Native.Core.Models.Uploads.UploadAsset(title + ".mp3", "mp3", "audio/mpeg", 3, () => Task.FromResult<Stream>(new MemoryStream([1, 2, 3]))));
        }
        Capture(window, outputDirectory, $"native-upload-review-{width}");
        if (width <= 1024)
            VerifyListViewport(view, "ReviewScroll", 80);
        var editFile = uploadPage.GetVisualDescendants().OfType<Button>().First(button => button.Tag is UploadDraftViewModel && button.IsEffectivelyVisible && (width <= 1024 ? button.Classes.Contains("draft-mobile-main") : button.Classes.Contains("icon-button")));
        editFile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture(window, outputDirectory, $"native-upload-editor-{width}");
        uploadPage.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Save changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (uploadPage.IsEditorOpen)
            throw new InvalidOperationException("The upload editor did not close.");
        Navigate(view, width, "Albums");
        Capture(window, outputDirectory, $"native-albums-{width}");
        if (width <= 1024)
            VerifyListViewport(view, "AlbumScroll", 24);
        fixture.ViewModel.Library.Editor.CreateAlbumCommand.Execute(null);
        Capture(window, outputDirectory, $"native-album-editor-{width}");
        fixture.PrepareSearch();
        Navigate(view, width, "Home");
        var searchInput = view.FindControl<TopBar>("TopBar")!.FindControl<TextBox>("SearchInput")!;
        searchInput.Text = "midnight";
        searchInput.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        var searchStarted = Environment.TickCount64;
        while (view.GetVisualDescendants().OfType<Native.Features.Search.SearchPage>().FirstOrDefault() is null && Environment.TickCount64 - searchStarted < 5000)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        WaitUntilIdle(fixture.ViewModel);
        Capture(window, outputDirectory, $"native-search-{width}");
        var songsFilter = view.GetVisualDescendants().OfType<Button>().Single(button => button.Tag as string == "songs" && button.Name == "SongsCategory");
        songsFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Capture(window, outputDirectory, $"native-search-songs-{width}");
        fixture.PrepareProfile();
        fixture.ViewModel.SearchText = "";
        fixture.Profile.LoadUserProfileAsync("layout-sample", cancellationToken: CancellationToken.None).GetAwaiter().GetResult();
        Capture(window, outputDirectory, $"native-profile-{width}");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        fixture.ViewModel.SearchText = "";
        Navigate(view, width, "Home");
        Capture(window, outputDirectory, $"native-home-light-{width}");
        if (width > 1024)
            VerifyPlayerInteraction(window, fixture.ViewModel);

        Close(window, view);
    }

    private static Window Show(MainView view, int width)
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        var window = new Window { Width = width, Height = 844, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void VerifyPlayerInteraction(Window window, MusifyViewModel viewModel)
    {
        var slider = window.GetVisualDescendants().OfType<Slider>().Single(control => control.Name == "ProgressSlider");
        var point = slider.TranslatePoint(new Point(slider.Bounds.Width * 0.75, slider.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        if (viewModel.Player.PositionSeconds < 110 || viewModel.Player.PositionSeconds > 140)
            throw new InvalidOperationException("Clicking the playback range did not seek the media engine.");
        var volume = window.GetVisualDescendants().OfType<Slider>().Single(control => control.Name == "VolumeSlider");
        point = volume.TranslatePoint(new Point(volume.Bounds.Width * 0.25, volume.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        if (viewModel.Player.Volume < 0.15 || viewModel.Player.Volume > 0.35)
            throw new InvalidOperationException("Clicking the volume range did not set the requested level.");
        Console.WriteLine("PASS: Player ranges seek and change volume through headless pointer input.");
    }

    private static void WaitUntilIdle(MusifyViewModel viewModel)
    {
        var started = Environment.TickCount64;
        do
        {
            Dispatcher.UIThread.RunJobs();
            if (!viewModel.IsLoading && !viewModel.Search.IsLoading)
            {
                Thread.Sleep(40);
                Dispatcher.UIThread.RunJobs();
                return;
            }

            Thread.Sleep(5);
        }
        while (Environment.TickCount64 - started < 5000);

        throw new TimeoutException("Visual fixture data did not finish loading.");
    }

    private static void VerifyListViewport(MainView view, string name, double bottomInset)
    {
        var page = (UserControl)view.FindControl<ContentControl>("PageHost")!.Content!;
        var scroll = page.FindControl<ScrollViewer>(name)!;
        if (name == "AlbumScroll" && !scroll.IsEffectivelyVisible)
        {
            var emptyArea = page.FindControl<Border>("EmptyArea")!;
            var emptyBottom = emptyArea.TranslatePoint(new Point(0, emptyArea.Bounds.Height), page)!.Value.Y;
            if (!emptyArea.IsEffectivelyVisible || Math.Abs(emptyBottom - (page.Bounds.Height - bottomInset)) > 1)
                throw new InvalidOperationException($"Empty album state does not fill the available area: bottom={emptyBottom}, page={page.Bounds.Height}.");
            return;
        }
        var bottom = scroll.TranslatePoint(new Point(0, scroll.Bounds.Height), page)!.Value.Y;
        if (scroll.Viewport.Height <= 0 || Math.Abs(bottom - (page.Bounds.Height - bottomInset)) > 1)
            throw new InvalidOperationException($"{name} does not fill the available list area: bottom={bottom}, page={page.Bounds.Height}.");
    }

    private static void StartReferencePlayback(MusifyViewModel viewModel)
    {
        var referenceTrack = viewModel.Library.MyTracks.FirstOrDefault(track => track.Title == "Raging Wolf")
            ?? throw new InvalidOperationException("The filled fixture is missing its initial player track.");
        var playTask = referenceTrack.PlayCommand.ExecuteAsync();
        var started = Environment.TickCount64;
        while (!playTask.IsCompleted && Environment.TickCount64 - started < 5000)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }

        playTask.GetAwaiter().GetResult();
        viewModel.Library.MyTracks.Remove(referenceTrack);
        viewModel.Player.Volume = 0.67;
        viewModel.Player.Seek(19);
        Dispatcher.UIThread.RunJobs();
    }

    internal static void Navigate(MainView view, int width, string destination)
    {
        if (width <= 1024 && destination is ("Favorites" or "Music" or "Albums"))
        {
            ClickTaggedButton(view.FindControl<BottomNavigation>("NavigationBar")!, "Library");
            var library = view.FindControl<ContentControl>("PageHost")?.Content as UserControl
                ?? throw new InvalidOperationException("Library navigation did not open a page.");
            ClickTaggedButton(library, destination);
            Dispatcher.UIThread.RunJobs();
            return;
        }

        var navigation = width > 1024
            ? (Control)view.FindControl<SideBar>("DesktopNavigation")!
            : view.FindControl<BottomNavigation>("NavigationBar")!;
        ClickTaggedButton(navigation, destination);
        Dispatcher.UIThread.RunJobs();
    }

    private static void ClickTaggedButton(Control root, string tag)
    {
        if (!Enum.TryParse<NativeRoute>(tag, out var route))
            throw new InvalidOperationException($"'{tag}' is not a route fixture key.");
        var button = root.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(item => item.Tag is NativeRoute itemRoute && itemRoute == route && item.IsVisible)
            ?? throw new InvalidOperationException($"No visible navigation button was found for '{tag}'.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    internal static void Capture(Window window, string directory, string name)
    {
        window.FocusManager?.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
        var transitionStarted = Environment.TickCount64;
        while (Environment.TickCount64 - transitionStarted < 240)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Thread.Sleep(8);
        }
        if (window.Content is MainView { DataContext: MusifyViewModel { HasError: true } failed })
            throw new InvalidOperationException(name + ": " + failed.ErrorMessage);
        for (var frameIndex = 0; frameIndex < 3; frameIndex++)
        {
            foreach (var visual in window.GetVisualDescendants())
                visual.InvalidateVisual();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        using var frame = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height), new Vector(96, 96));
        frame.Render(window);
        frame.Save(Path.Combine(directory, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        var layout = window.GetVisualDescendants().OfType<Control>().Where(control => control.IsEffectivelyVisible).Select(control => new
        {
            type = control.GetType().Name,
            control.Name,
            path = string.Join("/", control.GetVisualAncestors().OfType<Control>().Select(parent => parent.Name ?? parent.GetType().Name).Reverse()),
            position = control.TranslatePoint(default, window)?.ToString(),
            bounds = control.Bounds.Size.ToString(),
            text = (control as TextBlock)?.Text,
            fontSize = (control as TextBlock)?.FontSize,
            weight = (control as TextBlock)?.FontWeight.ToString(),
            color = (control as TextBlock)?.Foreground?.ToString()
        });
        File.WriteAllText(Path.Combine(directory, name + ".json"), System.Text.Json.JsonSerializer.Serialize(layout, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Rendered: " + name);
    }

    private static void Close(Window window, MainView view)
    {
        window.Close();
        view.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
    }

    private static DirectoryInfo FindNativeRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Native.slnx")))
            {
                return directory;
            }
        }

        throw new DirectoryNotFoundException("Could not locate Native.slnx from the visual harness directory.");
    }
}
