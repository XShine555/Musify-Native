using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Shared
{
    public static class EventTask
    {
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
