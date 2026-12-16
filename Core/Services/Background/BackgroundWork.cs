using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Background
{
    public sealed class BackgroundWork(ILogger<BackgroundWork> logger) : IAsyncDisposable
    {
        // Bounds the shutdown wait so a task that ignores cancellation cannot block the app from closing.
        static readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(5);

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        readonly Lock _gate = new Lock();

        readonly Dictionary<Task, string> _operations = [];

        // Completed by the last Run that was starting when disposal began. Null until disposal has to wait.
        TaskCompletionSource? _startsDrained;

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
                if (_starting == 0)
                    _startsDrained?.TrySetResult();
            }
        }

        public async ValueTask DisposeAsync()
        {
            Task startsDrained;
            lock (_gate)
            {
                if (_isDisposing)
                    return;

                _isDisposing = true;
                _startsDrained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if (_starting == 0)
                    _startsDrained.SetResult();

                startsDrained = _startsDrained.Task;
            }

            // Shutdown resumes off the captured context: the UI thread may be blocked by the caller waiting for this dispose.
            await _lifetime.CancelAsync().ConfigureAwait(false);

            // A Run that passed the disposal check is still registering its task. Wait for it so no operation is missed.
            await startsDrained.ConfigureAwait(false);
            var unfinished = TakeUnfinishedOperations();
            await WaitForCancelledOperationsAsync(unfinished).ConfigureAwait(false);
            _isLifetimeDisposed = true;
            _lifetime.Dispose();
        }

        IReadOnlyList<UnfinishedOperation> TakeUnfinishedOperations()
        {
            lock (_gate)
            {
                return _operations
                    .Where(entry => !entry.Key.IsCompleted)
                    .Select(entry => new UnfinishedOperation(entry.Key, entry.Value))
                    .ToArray();
            }
        }

        async Task WaitForCancelledOperationsAsync(IReadOnlyList<UnfinishedOperation> unfinished)
        {
            var allStopped = Task.WhenAll(unfinished.Select(operation => operation.Completion));
            var timeout = Task.Delay(_shutdownTimeout);
            await Task.WhenAny(allStopped, timeout).ConfigureAwait(false);
            if (allStopped.IsCompleted)
                return;

            foreach (var operation in unfinished.Where(operation => !operation.Completion.IsCompleted))
            {
                logger.LogWarning(
                    "Background operation {Operation} did not stop within {TimeoutSeconds} seconds after cancellation.",
                    operation.Name,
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

        sealed record UnfinishedOperation(Task Completion, string Name);
    }
}
