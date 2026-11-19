using System.Diagnostics;

namespace Musify.Native.Core.Shared
{
    /// <summary>
    /// Runs the asynchronous part of a callback that cannot return a <see cref="Task"/> (framework events and
    /// <c>ICommand.Execute</c>), so that every failure is caught and reported instead of crashing the process.
    /// </summary>
    public static class EventTask
    {
        public static void Run(Func<Task> work, Action<Exception> reportError)
        {
            _ = ObserveAsync(work, reportError);
        }

        public static void RunTraced(string operation, Func<Task> work)
        {
            Run(work, exception => Trace.WriteLine($"{operation}: {exception.GetType().Name}."));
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
