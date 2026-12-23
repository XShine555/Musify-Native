using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using Musify.Native.Platforms.Desktop;
using Musify.Native.VisualTests.Controls;
using Musify.Native.VisualTests.Pages.Admin;
using Musify.Native.VisualTests.Pages.Albums;
using Musify.Native.VisualTests.Pages.Editors;
using Musify.Native.VisualTests.Pages.Library;
using Musify.Native.VisualTests.Pages.Music;
using Musify.Native.VisualTests.Pages.Player;
using Musify.Native.VisualTests.Pages.Profile;
using Musify.Native.VisualTests.Platforms.Desktop;
using Musify.Native.VisualTests.Shell;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var workspaceRoot = FindNativeRoot();
            var outputDirectory = Path.GetFullPath(args.FirstOrDefault() ??
                Path.Combine(workspaceRoot.Parent!.FullName, ".artifacts", "native-parity"));
            Directory.CreateDirectory(outputDirectory);

            AppBuilder.Configure<VisualApplication>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false,
                    ShouldRenderOnUIThread = true
                })
                .SetupWithoutStarting();

            Task.Run(WindowsDpapiSessionStoreChecks.RunAsync).CompleteSynchronously();
            CompositionDialogChecks.Run();
            ArtworkLoadingChecks.RunAsync().CompleteSynchronously();

            if (args.Length >= 2 && args[1] == "devices")
            {
                DevicePickerChecks.Run(outputDirectory);
                return 0;
            }

            if (args.Length >= 2 && args[1] == "text-colors")
            {
                TextColorParityChecks.Run(outputDirectory);
                return 0;
            }

            if (args.Length >= 2 && args[1] == "text-raster")
            {
                TextRasterChecks.Run(outputDirectory);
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

            if (args.Length >= 2 && args[1] == "skeletons")
            {
                SkeletonChecks.Run(outputDirectory);
                return 0;
            }

            if (args.Length >= 2 && args[1] == "queue")
            {
                QueueChecks.Run(outputDirectory);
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

            if (args.Length >= 2 && args[1] == "virtualization")
            {
                VirtualizationChecks.Run();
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

            if (args.Length >= 2 && args[1] == "context-sheet")
            {
                ContextSheetChecks.Run(outputDirectory);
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

            if (args.Length >= 2 && args[1] == "layout-port")
            {
                LayoutPortChecks.Run(outputDirectory);
                return 0;
            }

            if (args.Length >= 2 && args[1] == "admin")
            {
                AdminAuditChecks.Run(outputDirectory);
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
                LivePageReplay.Run(
                    Path.Combine(workspaceRoot.FullName, ".artifacts", "page-audit", "api-snapshot.json"),
                    outputDirectory);
                return 0;
            }

            if (args.Length >= 3)
            {
                var width = int.Parse(args[1], CultureInfo.InvariantCulture);
                var state = Enum.Parse<VisualState>(args[2], ignoreCase: true);
                if (state == VisualState.Filled)
                    RouteCaptureChecks.CaptureFilledRoutes(width, outputDirectory);
                else
                    RouteCaptureChecks.CaptureState(width, state, outputDirectory);
                return 0;
            }

            foreach (var width in new[] { 390, 768, 1025, 1200, 1360 })
            {
                RouteCaptureChecks.CaptureState(width, VisualState.Anonymous, outputDirectory);
                RouteCaptureChecks.CaptureState(width, VisualState.Empty, outputDirectory);
                RouteCaptureChecks.CaptureFilledRoutes(width, outputDirectory);
            }

            QueueChecks.Run(outputDirectory);
            Console.WriteLine($"Rendered Native parity captures to {outputDirectory}");
            return 0;
        }

        static DirectoryInfo FindNativeRoot()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
                 directory != null;
                 directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Native.slnx")))
                {
                    return directory;
                }
            }

            throw new DirectoryNotFoundException("Could not locate Native.slnx from the visual harness directory.");
        }
    }
}
