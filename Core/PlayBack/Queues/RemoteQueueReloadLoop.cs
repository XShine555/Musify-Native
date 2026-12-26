using Microsoft.Extensions.Logging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueueReloadLoop(
        Func<CancellationToken, Task> reload,
        Action<Exception> reportError,
        IPlayBackPresence presence,
        SessionState session,
        TimeProvider timeProvider,
        ILogger logger) : IDisposable
    {
        const int ConnectedIntervalMultiplier = 6;

        readonly SemaphoreSlim _reloadRequested = new SemaphoreSlim(0, 1);

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        public async Task RunAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            var presenceTask = presence.RunAsync(cancellationToken);

            try
            {
                await ReloadPeriodicallyAsync(interval, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    await presenceTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    logger.LogDebug("The playback presence stopped with the queue polling.");
                }
            }
        }

        public void RequestReload()
        {
            try
            {
                _reloadRequested.Release();
            }
            catch (Exception exception)
                when (exception is SemaphoreFullException || exception is ObjectDisposedException)
            {
                logger.LogDebug("The playback queue already has a pending reload or is closing.");
            }
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
            _reloadRequested.Dispose();
        }

        async Task ReloadPeriodicallyAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
            var hasReportedFailure = false;

            while (!linked.IsCancellationRequested)
            {
                try
                {
                    var delay = presence.IsConnected ? interval * ConnectedIntervalMultiplier : interval;
                    await WaitForReloadAsync(delay, linked.Token).ConfigureAwait(false);
                    await reload(linked.Token).ConfigureAwait(false);
                    hasReportedFailure = false;
                }
                catch (OperationCanceledException)
                {
                    logger.LogDebug("A playback queue poll was cancelled.");
                }
                catch (SignInRequiredException) when (!session.IsSignedIn)
                {
                    logger.LogDebug("The playback queue poll waits for a signed-in user.");
                }
                catch (Exception exception) when (hasReportedFailure)
                {
                    logger.LogDebug(exception, "The playback queue is still unreachable.");
                }
                catch (Exception exception)
                {
                    hasReportedFailure = true;
                    reportError(exception);
                }
            }
        }

        async Task WaitForReloadAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            using var due = new CancellationTokenSource(delay, timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, due.Token);

            try
            {
                await _reloadRequested.WaitAsync(linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("The playback queue reload is due.");
            }
        }
    }
}
