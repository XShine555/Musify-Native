using Musify.Native.Core.Services.Artwork;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class ArtworkCachingHandler(FileResponseStore store) : DelegatingHandler
    {
        const string Scope = "artwork";

        const string ImageMediaTypePrefix = "image/";

        const string FallbackMediaType = "application/octet-stream";

        const string VersionMarker = "v=";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var uri = request.RequestUri;
            if (request.Method != HttpMethod.Get || uri == null)
                return await base.SendAsync(request, cancellationToken);

            var key = uri.AbsoluteUri;
            var isVersioned = IsVersioned(uri);
            if (isVersioned)
            {
                var cached = await store.ReadAsync(Scope, key, cancellationToken);
                if (cached != null)
                    return CachedResponses.Create(cached, FallbackMediaType, request);
            }

            HttpResponseMessage response;
            try
            {
                response = await base.SendAsync(request, cancellationToken);
            }
            catch (Exception exception) when (CachedResponses.IsConnectivityFailure(exception, cancellationToken))
            {
                var stale = await ServeStaleAsync(request, key, cancellationToken);
                if (stale == null)
                    throw;

                return stale;
            }

            if (CachedResponses.IsGatewayFailure(response.StatusCode))
            {
                var stale = await ServeStaleAsync(request, key, cancellationToken);
                if (stale == null)
                    return response;

                response.Dispose();

                return stale;
            }

            if (response.IsSuccessStatusCode && IsImage(response))
            {
                var body = await CachedResponses.BufferAsync(response, cancellationToken);
                if (body.Length <= ArtworkDownloader.MaximumArtworkBytes)
                    await store.WriteAsync(Scope, key, body, cancellationToken);
            }

            return response;
        }

        static bool IsVersioned(Uri uri) =>
            uri.Query.Contains($"&{VersionMarker}", StringComparison.Ordinal)
            || uri.Query.Contains($"?{VersionMarker}", StringComparison.Ordinal);

        static bool IsImage(HttpResponseMessage response) =>
            response.Content.Headers.ContentType?.MediaType?.StartsWith(
                ImageMediaTypePrefix,
                StringComparison.OrdinalIgnoreCase) == true;

        async Task<HttpResponseMessage?> ServeStaleAsync(
            HttpRequestMessage request,
            string key,
            CancellationToken cancellationToken)
        {
            var body = await store.ReadAsync(Scope, key, cancellationToken);

            return body == null ? null : CachedResponses.Create(body, FallbackMediaType, request);
        }
    }
}
