using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Api
{
    sealed class MusifyApiHttp
    {
        public const int DefaultPageSize = 50;

        const string EmptyBodyMessage = "The Musify API returned an empty response body.";

        static readonly HttpClient _storageHttpClient = new HttpClient();

        readonly HttpClient _httpClient;

        readonly Uri _baseAddress;

        readonly IAccessTokenProvider? _tokenProvider;

        readonly ILogger<MusifyApiClient> _logger;

        public MusifyApiHttp(
            HttpClient httpClient,
            MusifyApiOptions options,
            IAccessTokenProvider? tokenProvider,
            ILogger<MusifyApiClient> logger)
        {
            _httpClient = httpClient;
            _baseAddress = options.BaseAddress;
            _httpClient.BaseAddress = _baseAddress;
            _tokenProvider = tokenProvider;
            _logger = logger;
        }

        public Uri BaseAddress => _baseAddress;

        public Uri GetCoverUri(string collection, Guid id, CoverSize size) =>
            new Uri(BaseAddress, $"{collection}/{id:D}/cover?size={ToSizeValue(size)}");

        public Task<T> GetAsync<T>(string path, bool authenticated, CancellationToken cancellationToken) =>
            ReadAsync<T>(HttpMethod.Get, path, authenticated, EmptyBodyMessage, cancellationToken);

        public async Task<T> ReadAsync<T>(
            HttpMethod method,
            string path,
            bool authenticated,
            string emptyBodyMessage,
            CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken)
                .ConfigureAwait(false);
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            await EnsureSuccessAsync(response, cancellationToken);

            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken).ConfigureAwait(false)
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

        public async Task<bool> PostCreatedUnlessConflictAsync(
            string path, object body, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var response = await SendJsonAsync(HttpMethod.Post, path, body, authenticated: true, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Conflict)
                return false;

            await EnsureSuccessAsync(response, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Created)
                throw new InvalidDataException("The Musify API did not return HTTP 201 for the created resource.");

            return true;
        }

        public Task DeleteAsync(string path, bool authenticated, CancellationToken cancellationToken) =>
            SendNoContentAsync(HttpMethod.Delete, path, authenticated, cancellationToken);

        public async Task PutStorageObjectAsync(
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

            using var response = await _storageHttpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public static string BuildQuery(params (string Key, string? Value)[] values)
        {
            var parts = new List<string>();

            foreach (var (key, value) in values)
            {
                if (value == null)
                    continue;

                parts.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
            }

            return string.Join("&", parts);
        }

        async Task<T> SendJsonForResultAsync<T>(
            HttpMethod method,
            string path,
            object body,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var response = await SendJsonAsync(method, path, body, authenticated, cancellationToken)
                .ConfigureAwait(false);
            await EnsureSuccessAsync(response, cancellationToken);

            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException(EmptyBodyMessage);
        }

        async Task<HttpResponseMessage> SendJsonAsync(
            HttpMethod method,
            string path,
            object body,
            bool authenticated,
            CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken)
                .ConfigureAwait(false);

            var jsonTypeInfo = MusifyJsonContext.Default.GetTypeInfo(body.GetType())
                ?? throw new InvalidOperationException(
                    $"No source-generated JSON contract exists for {body.GetType().Name}.");

            request.Content = JsonContent.Create(body, jsonTypeInfo);
            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
        }

        async Task<HttpRequestMessage> CreateRequestAsync(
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

        async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            _logger.LogWarning("Musify request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw new MusifyApiException(
                response.StatusCode,
                $"Musify request failed with HTTP {(int)response.StatusCode}.");
        }

        static string ToSizeValue(CoverSize size) => size switch
        {
            CoverSize.Small => "small",
            CoverSize.Medium => "medium",
            CoverSize.Large => "large",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };

        static JsonTypeInfo<T> TypeInfo<T>()
        {
            var typeInfo = MusifyJsonContext.Default.GetTypeInfo(typeof(T));
            if (typeInfo is JsonTypeInfo<T> typed)
                return typed;

            throw new InvalidOperationException($"No JSON metadata is registered for {typeof(T).Name}.");
        }
    }
}
