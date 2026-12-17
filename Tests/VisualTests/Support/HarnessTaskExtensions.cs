#pragma warning disable VSTHRD002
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
