using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Native.Core.Api.Contracts;
using Native.Core.Services.Session;

namespace Native.Core.Api
{
    /// <summary>
    /// Shared transport for the Musify resource clients: base address, bearer token, source-generated JSON contracts,
    /// and status-code errors. Each request method is generic over its contract, so no reflection is involved.
    /// </summary>
    internal sealed class MusifyApiHttp
    {
        public const int DefaultPageSize = 50;

        private const string EmptyBodyMessage = "The Musify API returned an empty response body.";

        private static readonly HttpClient StorageHttpClient = new();

        private readonly HttpClient _httpClient;

        private readonly IAccessTokenProvider? _tokenProvider;

        public MusifyApiHttp(HttpClient httpClient, MusifyApiOptions options, IAccessTokenProvider? tokenProvider)
        {
            _httpClient = httpClient;
            _httpClient.BaseAddress = options.BaseAddress;
            _tokenProvider = tokenProvider;
        }

        public Uri BaseAddress => _httpClient.BaseAddress!;

        public Uri GetCoverUri(string collection, Guid id, CoverSize size) =>
            new(BaseAddress, $"{collection}/{id:D}/cover?size={ToSizeValue(size)}");

        public Task<T> GetAsync<T>(string path, bool authenticated, CancellationToken cancellationToken) =>
            ReadAsync<T>(HttpMethod.Get, path, authenticated, EmptyBodyMessage, cancellationToken);

        /// <summary>Sends a request without a body and reads the JSON response. A null body raises <paramref name="emptyBodyMessage"/>.</summary>
        public async Task<T> ReadAsync<T>(
            HttpMethod method,
            string path,
            bool authenticated,
            string emptyBodyMessage,
            CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);

            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                ?? throw new InvalidDataException(emptyBodyMessage);
        }

        public Task<T> PostAsync<T>(string path, object body, bool authenticated, CancellationToken cancellationToken) =>
            SendJsonForResultAsync<T>(HttpMethod.Post, path, body, authenticated, cancellationToken);

        public Task<T> PutAsync<T>(string path, object body, bool authenticated, CancellationToken cancellationToken) =>
            SendJsonForResultAsync<T>(HttpMethod.Put, path, body, authenticated, cancellationToken);

        public Task<T> PatchAsync<T>(string path, object body, bool authenticated, CancellationToken cancellationToken) =>
            SendJsonForResultAsync<T>(HttpMethod.Patch, path, body, authenticated, cancellationToken);

        public async Task SendJsonNoContentAsync(
            HttpMethod method,
            string path,
            object body,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var response = await SendJsonAsync(method, path, body, authenticated, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public async Task SendNoContentAsync(
            HttpMethod method,
            string path,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public Task DeleteAsync(string path, bool authenticated, CancellationToken cancellationToken) =>
            SendNoContentAsync(HttpMethod.Delete, path, authenticated, cancellationToken);

        public static async Task PutStorageObjectAsync(
            string uploadUrl,
            string contentType,
            Stream content,
            CancellationToken cancellationToken)
        {
            if (!Uri.TryCreate(uploadUrl, UriKind.Absolute, out var storageUri) ||
                (storageUri.Scheme != Uri.UriSchemeHttp && storageUri.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(storageUri.UserInfo) ||
                !string.IsNullOrEmpty(storageUri.Fragment))
            {
                throw new InvalidDataException("The Musify API returned an invalid upload URL.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl);
            request.Content = new StreamContent(content);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

            using var response = await StorageHttpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public static string BuildQuery(params (string Key, string? Value)[] values) =>
            string.Join(
                "&",
                values.Where(value => value.Value != null)
                    .Select(value => $"{Uri.EscapeDataString(value.Key)}={Uri.EscapeDataString(value.Value!)}"));

        private async Task<T> SendJsonForResultAsync<T>(
            HttpMethod method,
            string path,
            object body,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var response = await SendJsonAsync(method, path, body, authenticated, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);

            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                ?? throw new InvalidDataException(EmptyBodyMessage);
        }

        private async Task<HttpResponseMessage> SendJsonAsync(
            HttpMethod method,
            string path,
            object body,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken);

            var jsonTypeInfo = MusifyJsonContext.Default.GetTypeInfo(body.GetType())
                ?? throw new InvalidOperationException(
                    $"No source-generated JSON contract exists for {body.GetType().Name}.");

            request.Content = JsonContent.Create(body, jsonTypeInfo);
            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }

        private async Task<HttpRequestMessage> CreateRequestAsync(
            HttpMethod method,
            string path,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(method, path);
            try
            {
                if (_tokenProvider != null)
                {
                    var accessToken = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!string.IsNullOrWhiteSpace(accessToken))
                    {
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                    }
                }

                if (authenticated && request.Headers.Authorization == null)
                {
                    request.Dispose();
                    throw new InvalidOperationException("This operation requires an authenticated Musify session.");
                }

                return request;
            }
            catch
            {
                request.Dispose();
                throw;
            }
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            throw new MusifyApiException(
                response.StatusCode,
                $"Musify request failed with HTTP {(int)response.StatusCode}.");
        }

        private static string ToSizeValue(CoverSize size) => size switch
        {
            CoverSize.Small => "small",
            CoverSize.Medium => "medium",
            CoverSize.Large => "large",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };

        private static JsonTypeInfo<T> TypeInfo<T>() => (JsonTypeInfo<T>)MusifyJsonContext.Default.GetTypeInfo(typeof(T))!;
    }
}
