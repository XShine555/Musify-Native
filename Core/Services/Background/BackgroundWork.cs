using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Background
{
    public sealed class BackgroundWork(ILogger<BackgroundWork> logger) : IAsyncDisposable
    {
        // Bounds the shutdown wait so a task that ignores cancellation cannot block the app from closing.
        static readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(5);

        static readonly TimeSpan _runStartPollInterval = TimeSpan.FromMilliseconds(10);

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        readonly Lock _gate = new Lock();

        readonly Dictionary<Task, string> _operations = [];

        int _starting;

        bool _isDisposing;

        volatile bool _isLifetimeDisposed;

        public event Action<BackgroundFailure>? Failed;

        // After disposal the source's Token getter throws, so late readers get an already cancelled token.
        public CancellationToken ApplicationLifetime => _isLifetimeDisposed ? new CancellationToken(true) : _lifetime.Token;

        // The work starts on the caller's thread, so it keeps the caller's synchronization context.
        // The lock is not held while the work starts, so the work may call back into this service.
        public void Run(Func<CancellationToken, Task> work, string operation)
        {
            lock (_gate)
            {
                if (_isDisposing)
                {
                    logger.LogWarning("Background operation {Operation} was skipped because the app is closing.", operation);
                    return;
                }

                _starting++;
            }

            var started = RunObservedAsync(work, operation);
            lock (_gate)
            {
                _starting--;
                foreach (var finished in _operations.Keys.Where(task => task.IsCompleted).ToArray())
                    _operations.Remove(finished);

                _operations.Add(started, operation);
            }
        }

        public async ValueTask DisposeAsync()
        {
            lock (_gate)
            {
                if (_isDisposing)
                    return;

                _isDisposing = true;
            }

            // Shutdown resumes off the captured context: the UI thread may be blocked by the caller waiting for this dispose.
            await _lifetime.CancelAsync().ConfigureAwait(false);
            var (pending, pendingOperations) = await TakeUnfinishedOperationsAsync().ConfigureAwait(false);
            await WaitForCancelledOperationsAsync(pending, pendingOperations).ConfigureAwait(false);
            _isLifetimeDisposed = true;
            _lifetime.Dispose();
        }

        async Task<(Task[] Tasks, string[] Operations)> TakeUnfinishedOperationsAsync()
        {
            while (true)
            {
                lock (_gate)
                {
                    if (_starting == 0)
                    {
                        var unfinished = _operations.Where(entry => !entry.Key.IsCompleted).ToArray();
                        return (unfinished.Select(entry => entry.Key).ToArray(), unfinished.Select(entry => entry.Value).ToArray());
                    }
                }

                await Task.Delay(_runStartPollInterval).ConfigureAwait(false);
            }
        }

        async Task WaitForCancelledOperationsAsync(Task[] pending, string[] pendingOperations)
        {
            var allStopped = Task.WhenAll(pending);
            var timeout = Task.Delay(_shutdownTimeout);
            await Task.WhenAny(allStopped, timeout).ConfigureAwait(false);
            if (allStopped.IsCompleted)
                return;

            for (var index = 0; index < pending.Length; index++)
            {
                if (!pending[index].IsCompleted)
                    logger.LogWarning(
                        "Background operation {Operation} did not stop within {TimeoutSeconds} seconds after cancellation.",
                        pendingOperations[index],
                        _shutdownTimeout.TotalSeconds);
            }
        }

        async Task RunObservedAsync(Func<CancellationToken, Task> work, string operation)
        {
            try
            {
                await work(_lifetime.Token);
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                logger.LogDebug("Background operation {Operation} was cancelled.", operation);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Background operation {Operation} failed.", operation);
                Failed?.Invoke(new BackgroundFailure(operation, exception));
            }
        }
    }
}
