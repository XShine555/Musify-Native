using System.ComponentModel;

namespace Musify.Native.Core.Tests.Support
{
    static class PropertySignal
    {
        static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

        public static async Task WhenAsync(INotifyPropertyChanged source, Func<bool> condition)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            PropertyChangedEventHandler handler = (_, _) =>
            {
                if (condition())
                    done.TrySetResult();
            };
            source.PropertyChanged += handler;
            try
            {
                if (condition())
                    done.TrySetResult();

                await done.Task.WaitAsync(_timeout, TestContext.Current.CancellationToken);
            }
            finally
            {
                source.PropertyChanged -= handler;
            }
        }
    }
}
