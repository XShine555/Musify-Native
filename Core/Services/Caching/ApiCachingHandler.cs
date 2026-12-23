using Microsoft.Extensions.Logging;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class ApiCachingHandler : DelegatingHandler
    {
        const string AnonymousScope = "anonymous";

        const string JsonMediaType = "application/json";

        const string StreamSuffix = "/stream";

        readonly FileResponseStore _store;

        readonly SessionState _session;

        readonly ApiConnectivity _connectivity;

        readonly Uri _apiBaseAddress;

        readonly ILogger<ApiCachingHandler> _logger;

        public ApiCachingHandler(
            FileResponseStore store,
            SessionState session,
            ApiConnectivity connectivity,
            Uri apiBaseAddress,
            ILogger<ApiCachingHandler> logger)
        {
            _store = store;
            _session = session;
            _connectivity = connectivity;
            _apiBaseAddress = apiBaseAddress;
            _logger = logger;
            _session.Changed += OnSessionChanged;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (!IsCacheable(request))
                return await base.SendAsync(request, cancellationToken);

            var scope = _session.AccountId ?? AnonymousScope;
            var key = request.RequestUri?.PathAndQuery ?? string.Empty;

            HttpResponseMessage response;
            try
            {
                response = await base.SendAsync(request, cancellationToken);
            }
            catch (Exception exception) when (CachedResponses.IsConnectivityFailure(exception, cancellationToken))
            {
                var stale = await ServeStaleAsync(request, scope, key, cancellationToken);
                if (stale == null)
                    throw;

                return stale;
            }

            if (CachedResponses.IsGatewayFailure(response.StatusCode))
            {
                var stale = await ServeStaleAsync(request, scope, key, cancellationToken);
                if (stale == null)
                    return response;

                response.Dispose();

                return stale;
            }

            _connectivity.ReportReachable();

            var isAccountResponse = scope == AnonymousScope || request.Headers.Authorization != null;
            if (response.IsSuccessStatusCode && isAccountResponse && IsJson(response))
            {
                var body = await CachedResponses.BufferAsync(response, cancellationToken);
                await _store.WriteAsync(scope, key, body, cancellationToken);
            }

            return response;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _session.Changed -= OnSessionChanged;

            base.Dispose(disposing);
        }

        static bool IsJson(HttpResponseMessage response) =>
            string.Equals(response.Content.Headers.ContentType?.MediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase);

        bool IsCacheable(HttpRequestMessage request)
        {
            var uri = request.RequestUri;
            if (request.Method != HttpMethod.Get || uri == null)
                return false;

            return _apiBaseAddress.IsBaseOf(uri) && !uri.AbsolutePath.EndsWith(StreamSuffix, StringComparison.Ordinal);
        }

        async Task<HttpResponseMessage?> ServeStaleAsync(
            HttpRequestMessage request,
            string scope,
            string key,
            CancellationToken cancellationToken)
        {
            _connectivity.ReportUnreachable();

            var body = await _store.ReadAsync(scope, key, cancellationToken);
            if (body == null)
                return null;

            _logger.LogInformation("Serving a cached response for {RequestPath} while the API is unreachable.", request.RequestUri?.AbsolutePath);

            return CachedResponses.Create(body, JsonMediaType, request);
        }

        void OnSessionChanged(SessionChange change)
        {
            if (change.IdentityChanged && change.PreviousAccountId != null)
                _store.DeleteScope(change.PreviousAccountId);
        }
    }
}
