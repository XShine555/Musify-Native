using System.Net;
using System.Net.Http.Headers;

namespace Musify.Native.Core.Services.Caching
{
    public abstract class CachingHandler(BackgroundResponseStore store, string cachedMediaType, long maximumBodyBytes)
        : DelegatingHandler
    {
        protected abstract bool CanStore(CacheKey key, HttpRequestMessage request, HttpResponseMessage response);

        protected virtual void OnReachable()
        {
        }

        protected virtual void OnUnreachable()
        {
        }

        protected virtual void OnStored(CacheKey key)
        {
        }

        protected async Task<HttpResponseMessage> SendWithFallbackAsync(
            HttpRequestMessage request,
            CacheKey key,
            CancellationToken cancellationToken)
        {
            try
            {
                return await FetchAsync(request, key, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (IsConnectivityFailure(exception, cancellationToken))
            {
                OnUnreachable();
                var cached = await ReadCachedAsync(request, key, cancellationToken).ConfigureAwait(false);
                if (cached == null)
                    throw;

                return cached;
            }
        }

        protected async Task<HttpResponseMessage?> ReadCachedAsync(
            HttpRequestMessage request,
            CacheKey key,
            CancellationToken cancellationToken)
        {
            var body = await store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
            if (body == null)
                return null;

            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue(cachedMediaType);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content,
                RequestMessage = request
            };
        }

        static bool IsConnectivityFailure(Exception exception, CancellationToken cancellationToken) =>
            !cancellationToken.IsCancellationRequested
            && (exception is HttpRequestException || exception is TaskCanceledException);

        static bool IsGatewayFailure(HttpStatusCode statusCode) =>
            statusCode == HttpStatusCode.BadGateway
            || statusCode == HttpStatusCode.ServiceUnavailable
            || statusCode == HttpStatusCode.GatewayTimeout;

        async Task<HttpResponseMessage> FetchAsync(
            HttpRequestMessage request,
            CacheKey key,
            CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (IsGatewayFailure(response.StatusCode))
            {
                OnUnreachable();
                var cached = await ReadCachedAsync(request, key, cancellationToken).ConfigureAwait(false);
                if (cached == null)
                    return response;

                response.Dispose();

                return cached;
            }

            OnReachable();
            if (response.IsSuccessStatusCode && CanStore(key, request, response))
                await StoreAsync(response, key, cancellationToken).ConfigureAwait(false);

            return response;
        }

        async Task StoreAsync(HttpResponseMessage response, CacheKey key, CancellationToken cancellationToken)
        {
            if (response.Content.Headers.ContentLength > maximumBodyBytes)
                return;

            try
            {
                await response.Content.LoadIntoBufferAsync(maximumBodyBytes, cancellationToken).ConfigureAwait(false);
                var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                store.Write(key, body);
                OnStored(key);
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
    }
}
