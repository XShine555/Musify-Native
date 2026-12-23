using System.Net.Http.Headers;

namespace Musify.Native.Core.Services.Caching
{
    static class CachedResponses
    {
        public static HttpResponseMessage Create(byte[] body, string mediaType, HttpRequestMessage request)
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content,
                RequestMessage = request
            };
        }

        public static async Task<byte[]> BufferAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var content = new ByteArrayContent(body);
            foreach (var header in response.Content.Headers)
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);

            response.Content = content;

            return body;
        }

        public static bool IsConnectivityFailure(Exception exception, CancellationToken cancellationToken) =>
            !cancellationToken.IsCancellationRequested
            && (exception is HttpRequestException || exception is TaskCanceledException);

        public static bool IsGatewayFailure(HttpStatusCode statusCode) =>
            statusCode == HttpStatusCode.BadGateway
            || statusCode == HttpStatusCode.ServiceUnavailable
            || statusCode == HttpStatusCode.GatewayTimeout;
    }
}
