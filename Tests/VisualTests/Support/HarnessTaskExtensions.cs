// The console harness drives Avalonia from its single UI thread with synchronous pumping, so an awaited continuation
// would resume off that thread. These are the harness's only blocking waits; they disappear when the checks become
// async tests under Avalonia.Headless.XUnit (see Docs/Plan de pruebas visuales de Native.md).
#pragma warning disable VSTHRD002

namespace Musify.Native.VisualTests.Support
{
    static class HarnessTaskExtensions
    {
        public static void CompleteSynchronously(this Task task)
        {
            task.GetAwaiter().GetResult();
        }

        public static void CompleteSynchronously(this ValueTask task)
        {
            task.AsTask().GetAwaiter().GetResult();
        }

        public static T CompleteSynchronously<T>(this Task<T> task)
        {
            return task.GetAwaiter().GetResult();
        }
    }
}
