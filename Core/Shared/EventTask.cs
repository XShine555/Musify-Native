using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Shared
{
    public static class EventTask
    {
        // The only sanctioned start for work from a void callback (Closing, DetachedFromVisualTree, animation handlers).
        // Those callbacks cannot await, and BackgroundWork cannot host shutdown cleanup because that cleanup disposes it.
        // ObserveAsync catches every exception and passes it to reportError, so the discarded task never faults.
        public static void Run(Func<Task> work, Action<Exception> reportError)
        {
            _ = ObserveAsync(work, reportError);
        }

        public static void Run(Func<Task> work, ILogger logger, string operation)
        {
            Run(work, exception => logger.LogError(exception, "{Operation} failed.", operation));
        }

        static async Task ObserveAsync(Func<Task> work, Action<Exception> reportError)
        {
            try
            {
                await work();
            }
            catch (Exception exception)
            {
                reportError(exception);
            }
        }
    }
}
