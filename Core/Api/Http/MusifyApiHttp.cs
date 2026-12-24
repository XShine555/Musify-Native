using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Api.Http
{
    sealed class MusifyApiHttp
    {
        public const int DefaultPageSize = 50;

        const string EmptyBodyMessage = "The Musify API returned an empty response body.";

        const string JsonMediaType = "application/json";

        const string ProblemJsonMediaType = "application/problem+json";

        readonly HttpClient _httpClient;

        readonly HttpClient _storageClient;

        readonly IAccessTokenProvider _tokenProvider;

        readonly ILogger<MusifyApiHttp> _logger;

        public MusifyApiHttp(
            HttpClient httpClient,
            StorageHttpClient storage,
            MusifyApiOptions options,
            IAccessTokenProvider tokenProvider,
            ILogger<MusifyApiHttp> logger)
        {
            _httpClient = httpClient;
            _storageClient = storage.Client;
            BaseAddress = options.BaseAddress;
            _tokenProvider = tokenProvider;
            _logger = logger;
        }

        public Uri BaseAddress { get; }

        public Uri GetCoverUri(string collection, Guid id, CoverSize size) =>
            new Uri(BaseAddress, $"{collection}/{id:D}/cover?size={ToSizeValue(size)}");

        public static string BuildQuery(params IEnumerable<QueryParameter> parameters)
        {
            var parts = new List<string>();

            foreach (var parameter in parameters)
            {
                if (parameter.Value == null)
                    continue;

                parts.Add($"{Uri.EscapeDataString(parameter.Name)}={Uri.EscapeDataString(parameter.Value)}");
            }

            return string.Join("&", parts);
        }

        public Task<T> GetAsync<T>(string path, AuthRequirement authentication, CancellationToken cancellationToken) =>
            ReadAsync<T>(HttpMethod.Get, path, authentication, EmptyBodyMessage, cancellationToken);

        public async Task<T> ReadAsync<T>(
            HttpMethod method,
            string path,
            AuthRequirement authentication,
            string emptyBodyMessage,
            CancellationToken cancellationToken)
        {
            using var response = await SendAsync(method, path, content: null, authentication, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<T>(response, emptyBodyMessage, cancellationToken).ConfigureAwait(false);
        }

        public Task<TResult> PostAsync<TResult, TBody>(
            string path,
            TBody body,
            AuthRequirement authentication,
            CancellationToken cancellationToken) =>
            SendJsonForResultAsync<TResult, TBody>(HttpMethod.Post, path, body, authentication, cancellationToken);

        public Task<TResult> PutAsync<TResult, TBody>(
            string path,
            TBody body,
            AuthRequirement authentication,
            CancellationToken cancellationToken) =>
            SendJsonForResultAsync<TResult, TBody>(HttpMethod.Put, path, body, authentication, cancellationToken);

        public Task<TResult> PatchAsync<TResult, TBody>(
            string path,
            TBody body,
            AuthRequirement authentication,
            CancellationToken cancellationToken) =>
            SendJsonForResultAsync<TResult, TBody>(HttpMethod.Patch, path, body, authentication, cancellationToken);

        public async Task SendJsonNoContentAsync<TBody>(
            HttpMethod method,
            string path,
            TBody body,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            using var response = await SendAsync(
                method,
                path,
                CreateJsonContent(body),
                authentication,
                cancellationToken).ConfigureAwait(false);
        }

        public async Task SendNoContentAsync(
            HttpMethod method,
            string path,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            using var response = await SendAsync(method, path, content: null, authentication, cancellationToken)
                .ConfigureAwait(false);
        }

        public Task DeleteAsync(string path, AuthRequirement authentication, CancellationToken cancellationToken) =>
            SendNoContentAsync(HttpMethod.Delete, path, authentication, cancellationToken);

        public async Task<bool> PostCreatedUnlessConflictAsync<TBody>(
            string path,
            TBody body,
            CancellationToken cancellationToken)
        {
            using var response = await SendRequestAsync(
                HttpMethod.Post,
                path,
                CreateJsonContent(body),
                AuthRequirement.Required,
                cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Conflict)
                return false;

            await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.Created)
                throw new InvalidDataException("The Musify API did not return HTTP 201 for the created resource.");

            return true;
        }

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

            using var request = new HttpRequestMessage(HttpMethod.Put, storageUri);
            request.Content = new StreamContent(content);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

            using var response = await _storageClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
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
            var typeInfo = MusifyJsonContext.Default.GetTypeInfo(typeof(T))
                ?? PlayBackJsonContext.Default.GetTypeInfo(typeof(T));
            if (typeInfo is JsonTypeInfo<T> typed)
                return typed;

            throw new InvalidOperationException($"No JSON metadata is registered for {typeof(T).Name}.");
        }

        static JsonContent CreateJsonContent<TBody>(TBody body) => JsonContent.Create(body, TypeInfo<TBody>());

        static bool IsJson(HttpContent content)
        {
            var mediaType = content.Headers.ContentType?.MediaType;

            return string.Equals(mediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase)
                || string.Equals(mediaType, ProblemJsonMediaType, StringComparison.OrdinalIgnoreCase);
        }

        async Task<TResult> SendJsonForResultAsync<TResult, TBody>(
            HttpMethod method,
            string path,
            TBody body,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            using var response = await SendAsync(
                method,
                path,
                CreateJsonContent(body),
                authentication,
                cancellationToken).ConfigureAwait(false);

            return await ReadResultAsync<TResult>(response, EmptyBodyMessage, cancellationToken).ConfigureAwait(false);
        }

        async Task<HttpResponseMessage> SendAsync(
            HttpMethod method,
            string path,
            HttpContent? content,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync(method, path, content, authentication, cancellationToken)
                .ConfigureAwait(false);

            try
            {
                await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);

                return response;
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }

        async Task<HttpResponseMessage> SendRequestAsync(
            HttpMethod method,
            string path,
            HttpContent? content,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(method, new Uri(BaseAddress, path));
            request.Content = content;
            await AttachAccessTokenAsync(request, authentication, cancellationToken).ConfigureAwait(false);

            try
            {
                return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when ((exception is HttpRequestException || exception is TaskCanceledException)
                && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    exception,
                    "Musify request {Method} {Path} failed before a response arrived.",
                    method,
                    path);
                throw;
            }
        }

        async Task AttachAccessTokenAsync(
            HttpRequestMessage request,
            AuthRequirement authentication,
            CancellationToken cancellationToken)
        {
            var isSignInRequired = authentication.IsSignInRequired();
            var canSendWithoutToken = request.Method == HttpMethod.Get
                && authentication != AuthRequirement.RequiredWithToken;

            string? accessToken;
            try
            {
                accessToken = await _tokenProvider.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (canSendWithoutToken
                && !cancellationToken.IsCancellationRequested
                && (exception is HttpRequestException || exception is TaskCanceledException))
            {
                _logger.LogWarning(
                    exception,
                    "The access token could not be refreshed; sending {Path} without it.",
                    request.RequestUri?.AbsolutePath);

                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                return;
            }

            if (isSignInRequired && _tokenProvider.IsOfflineSession)
            {
                if (canSendWithoutToken)
                    return;

                throw new HttpRequestException("The Musify API is not reachable while offline.");
            }

            if (isSignInRequired)
                throw new SignInRequiredException();
        }

        async Task<T> ReadResultAsync<T>(
            HttpResponseMessage response,
            string emptyBodyMessage,
            CancellationToken cancellationToken)
        {
            var result = await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                .ConfigureAwait(false);

            return result ?? throw new InvalidDataException(emptyBodyMessage);
        }

        async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
                return;

            var problem = await ReadProblemAsync(response, cancellationToken).ConfigureAwait(false);
            var statusCode = (int)response.StatusCode;
            _logger.LogWarning(
                "Musify request failed with HTTP {StatusCode}. Problem title: {ProblemTitle}. " +
                "Problem detail: {ProblemDetail}.",
                statusCode,
                problem?.Title,
                problem?.Detail);

            var message = $"Musify request failed with HTTP {statusCode}.";
            if (problem == null)
                throw new MusifyApiException(response.StatusCode, message);

            throw new MusifyApiException(response.StatusCode, message, problem);
        }

        async Task<ProblemDetails?> ReadProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (!IsJson(response.Content))
                return null;

            try
            {
                return await response.Content.ReadFromJsonAsync(TypeInfo<ProblemDetails>(), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JsonException exception)
            {
                _logger.LogDebug(exception, "The error response body is not a problem document.");

                return null;
            }
        }
    }
}
