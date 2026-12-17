using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Platforms.Desktop.SessionStores;

namespace Musify.Native.VisualTests.Platforms.Desktop
{
    static class WindowsDpapiSessionStoreChecks
    {
        public static async Task RunAsync()
        {
            if (!OperatingSystem.IsWindows())
                return;

            var workspaceRoot = FindNativeRoot();
            var directory = Path.Combine(workspaceRoot.FullName, ".artifacts", "refactor", "phase-2",
                "dpapi-session-test-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(directory, "session.bin");
            try
            {
                var store = new WindowsDpapiSessionStore(path, NullLogger<WindowsDpapiSessionStore>.Instance);
                Assert(await store.LoadAsync(cancellationToken: CancellationToken.None) == null,
                    "DPAPI store starts empty");
                Assert(await store.SaveAsync("secret-refresh-token", cancellationToken: CancellationToken.None),
                    "DPAPI store saves");
                Assert(await store.LoadAsync(cancellationToken: CancellationToken.None) == "secret-refresh-token",
                    "DPAPI store round-trips");
                Assert(!Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)).Contains("secret-refresh-token"),
                    "DPAPI blob is not plaintext");

                await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
                Assert(await store.LoadAsync(cancellationToken: CancellationToken.None) == null && !File.Exists(path),
                    "Corrupt DPAPI blob is discarded");

                await store.SaveAsync("again", cancellationToken: CancellationToken.None);
                await store.ClearAsync(cancellationToken: CancellationToken.None);
                Assert(await store.LoadAsync(cancellationToken: CancellationToken.None) == null, "DPAPI store clears");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("Session store check failed: " + message);
        }

        static DirectoryInfo FindNativeRoot()
        {
            DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Native.slnx")))
            {
                directory = directory.Parent;
            }

            return directory ?? throw new DirectoryNotFoundException("Could not locate the Native project root.");
        }
    }
}
