using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using Musify.Native.VisualTests.Platforms.Desktop;

namespace Musify.Native.VisualTests
{
    static class Program
    {
        const string AllModes = "all";

        [STAThread]
        static int Main(string[] args)
        {
            var workspaceRoot = FindNativeRoot();
            var outputDirectory = Path.GetFullPath(args.FirstOrDefault() ??
                Path.Combine(workspaceRoot.Parent!.FullName, ".artifacts", "native-parity"));
            Directory.CreateDirectory(outputDirectory);

            var modes = VisualModes.Create(workspaceRoot.FullName);
            var modeName = args.ElementAtOrDefault(1) ?? VisualModes.Routes;
            var mode = FindMode(modes, modeName, args, workspaceRoot.FullName);
            if (mode == null && modeName != AllModes)
            {
                Console.WriteLine($"FAIL: '{modeName}' is not a mode. Use {AllModes}, live, <width> <state> or one of: "
                    + string.Join(", ", modes.Select(item => item.Name)) + ".");
                return 1;
            }

            AppBuilder.Configure<VisualApplication>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false,
                    ShouldRenderOnUIThread = true
                })
                .SetupWithoutStarting();

            var isPassed = TryRun(new VisualMode("startup", _ => RunStartupChecks()), outputDirectory);
            isPassed &= mode == null ? RunAll(modes, outputDirectory) : TryRun(mode, outputDirectory);
            Console.WriteLine(isPassed ? $"All checks passed. Captures: {outputDirectory}" : "Some checks failed.");

            return isPassed ? 0 : 1;
        }

        static VisualMode? FindMode(
            IReadOnlyList<VisualMode> modes,
            string name,
            string[] args,
            string workspaceRoot)
        {
            if (name == "live")
                return VisualModes.CreateLive(workspaceRoot);

            if (args.Length >= 3
                && int.TryParse(name, CultureInfo.InvariantCulture, out var width)
                && Enum.TryParse<VisualState>(args[2], ignoreCase: true, out var state))
                return VisualModes.CreateCapture(width, state);

            return modes.FirstOrDefault(mode => mode.Name == name);
        }

        static void RunStartupChecks()
        {
            Task.Run(WindowsDpapiSessionStoreChecks.RunAsync).CompleteSynchronously();
            CompositionDialogChecks.Run();
            ArtworkLoadingChecks.RunAsync().CompleteSynchronously();
        }

        static bool RunAll(IReadOnlyList<VisualMode> modes, string outputDirectory)
        {
            var failed = new List<string>();
            foreach (var mode in modes)
            {
                Console.WriteLine($"Mode: {mode.Name}");
                var modeDirectory = Path.Combine(outputDirectory, mode.Name);
                Directory.CreateDirectory(modeDirectory);
                if (!TryRun(mode, modeDirectory))
                    failed.Add(mode.Name);
            }

            Console.WriteLine($"Modes passed: {modes.Count - failed.Count} of {modes.Count}.");
            if (failed.Count > 0)
                Console.WriteLine($"Modes failed: {string.Join(", ", failed)}.");

            return failed.Count == 0;
        }

        static bool TryRun(VisualMode mode, string outputDirectory)
        {
            try
            {
                mode.Run(outputDirectory);

                return true;
            }
            catch (Exception exception)
            {
                Console.WriteLine($"FAIL: {mode.Name}: {exception}");

                return false;
            }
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
