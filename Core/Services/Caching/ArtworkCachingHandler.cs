using Musify.Native.Core.Services.Artwork;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class ArtworkCachingHandler(BackgroundResponseStore store)
        : CachingHandler(store, FallbackMediaType, ArtworkDownloader.MaximumArtworkBytes)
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
                return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

            var key = new CacheKey(Scope, uri.AbsoluteUri);
            if (IsVersioned(uri))
            {
                var cached = await ReadCachedAsync(request, key, cancellationToken).ConfigureAwait(false);
                if (cached != null)
                    return cached;
            }

            return await SendWithFallbackAsync(request, key, cancellationToken).ConfigureAwait(false);
        }

        protected override bool CanStore(CacheKey key, HttpRequestMessage request, HttpResponseMessage response) =>
            response.Content.Headers.ContentType?.MediaType?.StartsWith(
                ImageMediaTypePrefix,
                StringComparison.OrdinalIgnoreCase) == true;

        static bool IsVersioned(Uri uri) =>
            uri.Query.Contains($"&{VersionMarker}", StringComparison.Ordinal)
            || uri.Query.Contains($"?{VersionMarker}", StringComparison.Ordinal);
    }
}
