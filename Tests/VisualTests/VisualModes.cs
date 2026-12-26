using Musify.Native.VisualTests.Pages.Admin;

namespace Musify.Native.VisualTests
{
    static class VisualModes
    {
        public const string Routes = "routes";

        static readonly int[] _routeWidths = [390, 768, 1025, 1200, 1360];

        public static IReadOnlyList<VisualMode> Create(string workspaceRoot) =>
        [
            new VisualMode(Routes, CaptureRoutes),
            new VisualMode("devices", DevicePickerChecks.Run),
            new VisualMode("text-colors", TextColorParityChecks.Run),
            new VisualMode("interactions", InteractionChecks.Run),
            new VisualMode("window", DesktopWindowChecks.Run),
            new VisualMode("icons", outputDirectory => IconRenderChecks.Run(outputDirectory, workspaceRoot)),
            new VisualMode("scroll-extent", _ => ReportScrollExtents()),
            new VisualMode("compact-hover", _ => CompactHoverChecks.Run()),
            new VisualMode("progress-track", ProgressTrackChecks.Run),
            new VisualMode("now-playing", NowPlayingChecks.Run),
            new VisualMode("skeletons", SkeletonChecks.Run),
            new VisualMode("queue", QueueChecks.Run),
            new VisualMode("pages", PageInteractionChecks.Run),
            new VisualMode("editors", EditorAuditChecks.Run),
            new VisualMode("virtualization", _ => VirtualizationChecks.Run()),
            new VisualMode("lists", ListAuditChecks.Run),
            new VisualMode("catalog", CatalogAuditChecks.Run),
            new VisualMode("album-parity", AlbumParityChecks.Run),
            new VisualMode("context-sheet", ContextSheetChecks.Run),
            new VisualMode("album-context", AlbumContextChecks.Run),
            new VisualMode("library-profile", LibraryProfileParityChecks.Run),
            new VisualMode("music-geometry", MusicGeometryChecks.Run),
            new VisualMode("layout-port", LayoutPortChecks.Run),
            new VisualMode("admin", AdminAuditChecks.Run),
            new VisualMode("states", StateAuditChecks.Run),
            new VisualMode("profile", ProfileAuditChecks.Run),
            new VisualMode("collections", CollectionAuditChecks.Run),
            new VisualMode("upload", UploadAuditChecks.Run)
        ];

        public static VisualMode CreateLive(string workspaceRoot) => new VisualMode(
            "live",
            outputDirectory => LivePageReplay.Run(
                Path.Combine(workspaceRoot, ".artifacts", "page-audit", "api-snapshot.json"),
                outputDirectory));

        public static VisualMode CreateCapture(int width, VisualState state) => new VisualMode(
            $"{width} {state}",
            outputDirectory =>
            {
                if (state == VisualState.Filled)
                    RouteCaptureChecks.CaptureFilledRoutes(width, outputDirectory);
                else
                    RouteCaptureChecks.CaptureState(width, state, outputDirectory);
            });

        static void CaptureRoutes(string outputDirectory)
        {
            foreach (var width in _routeWidths)
            {
                RouteCaptureChecks.CaptureState(width, VisualState.Anonymous, outputDirectory);
                RouteCaptureChecks.CaptureState(width, VisualState.Empty, outputDirectory);
                RouteCaptureChecks.CaptureFilledRoutes(width, outputDirectory);
            }

            QueueChecks.Run(outputDirectory);
        }

        static void ReportScrollExtents()
        {
            foreach (var state in Enum.GetValues<VisualState>())
                ScrollExtentChecks.Run(state);
        }
    }
}
