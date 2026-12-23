using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueuePolling(IRemoteQueue remoteQueue, ILogger logger)
    {
        static readonly TimeSpan _interval = TimeSpan.FromSeconds(5);

        CancellationTokenSource? _cancellation;

        Task? _running;

        public void Start(CancellationToken cancellationToken)
        {
            _cancellation?.Cancel();
            _cancellation?.Dispose();

            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _running = remoteQueue.StartPollingAsync(_interval, _cancellation.Token);
        }

        public void Cancel() => _cancellation?.Cancel();

        public async Task StopAsync()
        {
            Cancel();
            var running = _running;

            try
            {
                if (running != null)
                    await running;
            }
            catch (OperationCanceledException)
            {
                logger.LogDebug("Remote queue polling stopped for disposal.");
            }
            finally
            {
                _cancellation?.Dispose();
                _cancellation = null;
            }
        }
    }
}
