using Musify.Native.Core.Session;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class ApiCachingHandler : CachingHandler
    {
        const string AnonymousScope = "anonymous";

        const string JsonMediaType = "application/json";

        const string StreamSuffix = "/stream";

        const long MaximumBodyBytes = 16L * 1024 * 1024;

        const string AdministrationPath = "admin/";

        static readonly string[] _searchParameters = ["name=", "title=", "usernameSearch=", "search="];

        readonly BackgroundResponseStore _store;

        readonly SessionState _session;

        readonly ApiConnectivity _connectivity;

        readonly Uri _apiBaseAddress;

        public ApiCachingHandler(
            BackgroundResponseStore store,
            SessionState session,
            ApiConnectivity connectivity,
            Uri apiBaseAddress)
            : base(store, JsonMediaType, MaximumBodyBytes)
        {
            _store = store;
            _session = session;
            _connectivity = connectivity;
            _apiBaseAddress = apiBaseAddress;
            _session.Changed += OnSessionChanged;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var uri = request.RequestUri;
            if (uri == null || !IsCacheable(request.Method, uri))
                return base.SendAsync(request, cancellationToken);

            var key = new CacheKey(_session.AccountId ?? AnonymousScope, uri.PathAndQuery);

            return SendWithFallbackAsync(request, key, cancellationToken);
        }

        protected override bool CanStore(CacheKey key, HttpRequestMessage request, HttpResponseMessage response)
        {
            var isAccountResponse = key.Scope == AnonymousScope || request.Headers.Authorization != null;
            var mediaType = response.Content.Headers.ContentType?.MediaType;

            return isAccountResponse && string.Equals(mediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase);
        }

        protected override void OnReachable() => _connectivity.ReportReachable();

        protected override void OnUnreachable() => _connectivity.ReportUnreachable();

        protected override void OnStored(CacheKey key)
        {
            if (key.Scope != AnonymousScope && key.Scope != _session.AccountId)
                _store.DeleteScope(key.Scope);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _session.Changed -= OnSessionChanged;

            base.Dispose(disposing);
        }

        bool IsCacheable(HttpMethod method, Uri uri) =>
            method == HttpMethod.Get
            && _apiBaseAddress.IsBaseOf(uri)
            && !uri.AbsolutePath.EndsWith(StreamSuffix, StringComparison.Ordinal)
            && !IsAdministration(uri)
            && !IsSearch(uri);

        bool IsAdministration(Uri uri) =>
            _apiBaseAddress.MakeRelativeUri(uri).OriginalString.StartsWith(AdministrationPath, StringComparison.Ordinal);

        static bool IsSearch(Uri uri) =>
            uri.Query.TrimStart('?').Split('&').Any(parameter =>
                _searchParameters.Any(name => parameter.StartsWith(name, StringComparison.Ordinal)));

        void OnSessionChanged(SessionChange change)
        {
            if (change.IdentityChanged && change.PreviousAccountId != null)
                _store.DeleteScope(change.PreviousAccountId);
        }
    }
}
