// The harness drives Avalonia from a single UI thread and must block it until a task finishes; the waits below pump the
// dispatcher so that the task's own continuations can run on that thread.
#pragma warning disable VSTHRD002 // reason: the visual harness is the one place that blocks the UI thread on purpose
using Avalonia.Threading;

namespace Musify.Native.VisualTests.Support
{
    static class HarnessTaskExtensions
    {
        public static void CompleteSynchronously(this Task task)
        {
            PumpUntilComplete(task);
            task.GetAwaiter().GetResult();
        }

        public static void CompleteSynchronously(this ValueTask task)
        {
            var asTask = task.AsTask();
            PumpUntilComplete(asTask);
            asTask.GetAwaiter().GetResult();
        }

        public static T CompleteSynchronously<T>(this Task<T> task)
        {
            PumpUntilComplete(task);
            return task.GetAwaiter().GetResult();
        }

        // Continuations of the waited task may need the UI thread, so the wait runs its queued jobs instead of blocking.
        static void PumpUntilComplete(Task task)
        {
            if (!Dispatcher.UIThread.CheckAccess())
                return;

            while (!task.IsCompleted)
            {
                Dispatcher.UIThread.RunJobs();
                if (!task.IsCompleted)
                    Thread.Sleep(1);
            }
        }
    }
}
