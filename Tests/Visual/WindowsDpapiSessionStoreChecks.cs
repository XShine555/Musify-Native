using System.Text;
using Native.Platforms.Desktop;

namespace Native.Tests.Visual;

internal static class WindowsDpapiSessionStoreChecks
{
    public static async Task RunAsync()
    {
        if (!OperatingSystem.IsWindows()) return;

        var workspaceRoot = FindNativeRoot();
        var directory = Path.Combine(workspaceRoot.FullName, ".artifacts", "refactor", "phase-2",
            "dpapi-session-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "session.bin");
        try
        {
            var store = new WindowsDpapiSessionStore(path);
            Assert(await store.LoadAsync() is null, "DPAPI store starts empty");
            Assert(await store.SaveAsync("secret-refresh-token"), "DPAPI store saves");
            Assert(await store.LoadAsync() == "secret-refresh-token", "DPAPI store round-trips");
            Assert(!Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)).Contains("secret-refresh-token"), "DPAPI blob is not plaintext");

            await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
            Assert(await store.LoadAsync() is null && !File.Exists(path), "Corrupt DPAPI blob is discarded");

            await store.SaveAsync("again");
            await store.ClearAsync();
            Assert(await store.LoadAsync() is null, "DPAPI store clears");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Session store check failed: " + message);
    }

    private static DirectoryInfo FindNativeRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Native.csproj")))
        {
            directory = directory.Parent;
        }

        return directory ?? throw new DirectoryNotFoundException("Could not locate the Native project root.");
    }
}
