using Google.Common.Util.Concurrent;
using Java.Util.Concurrent;

namespace Musify.Native.Platforms.Android
{
    public sealed class CompletedFuture : Java.Lang.Object, IListenableFuture
    {
        public bool IsCancelled => false;

        public bool IsDone => true;

        public void AddListener(Java.Lang.IRunnable? listener, IExecutor? executor) => executor?.Execute(listener);

        public bool Cancel(bool mayInterruptIfRunning) => false;

        public Java.Lang.Object? Get() => null;

        public Java.Lang.Object? Get(long timeout, TimeUnit? unit) => null;
    }
}
