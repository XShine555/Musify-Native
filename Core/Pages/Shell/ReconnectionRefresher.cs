using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class ReconnectionRefresher
    {
        static readonly TimeSpan _probeInterval = TimeSpan.FromSeconds(20);

        readonly ApiConnectivity _connectivity;

        readonly IConnectivityProbe _probe;

        readonly ISessionRefresh _refresh;

        readonly BackgroundWork _background;

        readonly IUiDispatcher _dispatcher;

        readonly TimeProvider _time;

        readonly ILogger<ReconnectionRefresher> _logger;

        int _isProbing;

        public ReconnectionRefresher(
            ApiConnectivity connectivity,
            IConnectivityProbe probe,
            ISessionRefresh refresh,
            BackgroundWork background,
            IUiDispatcher dispatcher,
            TimeProvider time,
            ILogger<ReconnectionRefresher> logger)
        {
            _connectivity = connectivity;
            _probe = probe;
            _refresh = refresh;
            _background = background;
            _dispatcher = dispatcher;
            _time = time;
            _logger = logger;
            _connectivity.OfflineChanged += OnOfflineChanged;
        }

        void OnOfflineChanged(bool isOffline)
        {
            if (!isOffline)
            {
                _dispatcher.Post(() => _background.Run(_refresh.RefreshAsync, "Refresh after reconnecting"));
                return;
            }

            if (Interlocked.Exchange(ref _isProbing, 1) == 1)
                return;

            _background.Run(ProbeUntilOnlineAsync, "Probe the connection");
        }

        async Task ProbeUntilOnlineAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (_connectivity.IsOffline)
                {
                    await Task.Delay(_probeInterval, _time, cancellationToken);
                    await TryProbeAsync(cancellationToken);
                }
            }
            finally
            {
                Volatile.Write(ref _isProbing, 0);
            }
        }

        async Task TryProbeAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _probe.ProbeAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested
                && (exception is HttpRequestException || exception is TaskCanceledException))
            {
                _logger.LogDebug(exception, "The connection probe did not reach the API.");
            }
        }
    }
}
