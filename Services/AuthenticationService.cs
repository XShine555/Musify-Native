using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Native.Models;

#if ANDROID
using Android.Content;
#endif

namespace Native.Services
{
    public sealed class AuthenticationService : IAuthenticationSession
    {
        private static readonly TimeSpan CallbackTimeout = TimeSpan.FromMinutes(5);
#if ANDROID
        private static TaskCompletionSource<Uri>? _androidCallback;
#endif
        private readonly HttpClient _httpClient;
        private readonly NativeAuthOptions? _options;
        private readonly string? _configurationError;
        private readonly ISecureSessionStore _sessionStore;
        private bool _restoreAttempted;
        private readonly SemaphoreSlim _tokenLock = new(1, 1);
        private OidcMetadata? _metadata;
        private string? _accessToken;
        private string? _refreshToken;
        private DateTimeOffset _accessTokenExpiresAt;
        private string? _pendingState;
        private string? _pendingVerifier;

        public AuthenticationService(HttpClient httpClient, NativeAuthOptions? options = null, ISecureSessionStore? sessionStore = null)
        {
            _httpClient = httpClient;
            _sessionStore = sessionStore ?? new NullSessionStore();
            if (options != null)
            {
                _options = options;
            }
            else
            {
                try
                {
                    _options = NativeAuthOptions.FromEnvironment();
                }
                catch (InvalidOperationException exception)
                {
                    _configurationError = exception.Message;
                }
            }
        }

        public AuthenticatedUser? CurrentUser { get; private set; }
        public bool IsConfigured => _options != null;
        public event EventHandler? CurrentUserChanged;

        public async Task SignInAsync(CancellationToken cancellationToken = default)
        {
            EnsureConfigured();
            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                _metadata ??= await LoadMetadataAsync(cancellationToken);
                var state = CreateRandomValue();
                var verifier = CreateRandomValue();
                _pendingState = state;
                _pendingVerifier = verifier;
                var challenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
                var authorizeUri = BuildAuthorizationUri(_metadata.AuthorizationEndpoint, state, challenge);
                await LaunchBrowserAndWaitForCallbackAsync(authorizeUri, cancellationToken);
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        public async Task SignOutAsync(CancellationToken cancellationToken = default)
        {
            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                _accessToken = null;
                _refreshToken = null;
                _accessTokenExpiresAt = DateTimeOffset.MinValue;
                _pendingState = null;
                _pendingVerifier = null;
                CurrentUser = null;
                await ClearStoredSessionAsync();
            }
            finally
            {
                _tokenLock.Release();
            }

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            if (_options == null || string.IsNullOrWhiteSpace(_accessToken))
            {
                return null;
            }

            if (_accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            {
                return _accessToken;
            }

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                if (_accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
                {
                    return _accessToken;
                }

                if (string.IsNullOrWhiteSpace(_refreshToken))
                {
                    await ClearSessionAsync();
                    return null;
                }

                _metadata ??= await LoadMetadataAsync(cancellationToken);
                var refreshed = await RequestTokensAsync(new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = _refreshToken,
                    ["client_id"] = _options.ClientId
                }, cancellationToken);
                ApplyTokens(refreshed);
                await PersistRefreshTokenAsync();
                return _accessToken;
            }
            catch (OidcTokenEndpointException exception) when (exception.ErrorCode == "invalid_grant")
            {
                await ClearSessionAsync();
                return null;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        public static bool HandleCallback(Uri callbackUri)
        {
#if ANDROID
            var pendingCallback = _androidCallback;
            if (pendingCallback == null || pendingCallback.Task.IsCompleted)
            {
                return false;
            }

            return pendingCallback.TrySetResult(callbackUri);
#else
            return false;
#endif
        }

        private async Task LaunchBrowserAndWaitForCallbackAsync(Uri authorizeUri, CancellationToken cancellationToken)
        {
#if ANDROID
            var callbackSource = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
            _androidCallback = callbackSource;
            var intent = new Intent(Intent.ActionView, Android.Net.Uri.Parse(authorizeUri.AbsoluteUri));
            intent.AddFlags(ActivityFlags.NewTask);
            Android.App.Application.Context.StartActivity(intent);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(CallbackTimeout);
            using var registration = timeout.Token.Register(() => callbackSource.TrySetCanceled(timeout.Token));
            try
            {
                await CompleteSignInAsync(await callbackSource.Task, cancellationToken);
            }
            finally
            {
                _androidCallback = null;
            }
#else
            if (_options!.RedirectUri.Scheme != Uri.UriSchemeHttp || !_options.RedirectUri.IsLoopback || _options.RedirectUri.Port <= 0)
            {
                throw new InvalidOperationException("Desktop sign-in requires a registered HTTP loopback redirect URI with a fixed port.");
            }

            var prefix = $"{_options.RedirectUri.Scheme}://{_options.RedirectUri.Authority}/";
            using var listener = new HttpListener();
            listener.Prefixes.Add(prefix);
            listener.Start();
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(CallbackTimeout);
            var callbackTask = WaitForLoopbackCallbackAsync(listener, _options.RedirectUri, timeoutSource.Token);
            Process.Start(new ProcessStartInfo(authorizeUri.AbsoluteUri) { UseShellExecute = true });
            var callbackUri = await callbackTask;
            await CompleteSignInAsync(callbackUri, cancellationToken);
#endif
        }

#if !ANDROID
        private async Task<Uri> WaitForLoopbackCallbackAsync(HttpListener listener, Uri redirectUri, CancellationToken cancellationToken)
        {
            while (true)
            {
                var context = await listener.GetContextAsync().WaitAsync(cancellationToken);
                var callbackUri = context.Request.Url;
                if (callbackUri == null || !SameRedirect(callbackUri, redirectUri))
                {
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                    continue;
                }

                context.Response.StatusCode = 200;
                context.Response.ContentType = "text/plain; charset=utf-8";
                var body = Encoding.UTF8.GetBytes("Sign-in completed. You can return to Musify.");
                await context.Response.OutputStream.WriteAsync(body, cancellationToken);
                context.Response.Close();
                return callbackUri;
            }
        }
#endif

        private async Task CompleteSignInAsync(Uri callbackUri, CancellationToken cancellationToken)
        {
            if (_pendingState == null || _pendingVerifier == null || !SameRedirect(callbackUri, _options!.RedirectUri))
            {
                throw new InvalidOperationException("The OIDC callback does not match the pending sign-in request.");
            }

            var query = ParseQuery(callbackUri.Query);
            if (!query.TryGetValue("state", out var state) || !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(state), Encoding.UTF8.GetBytes(_pendingState)))
            {
                throw new InvalidOperationException("The OIDC callback state was invalid.");
            }

            if (query.TryGetValue("error", out var errorCode))
            {
                throw new InvalidOperationException($"The identity provider returned sign-in error '{errorCode}'.");
            }

            if (!query.TryGetValue("code", out var code))
            {
                throw new InvalidOperationException("The OIDC callback did not include an authorization code.");
            }

            _metadata ??= await LoadMetadataAsync(cancellationToken);
            var tokens = await RequestTokensAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _options.RedirectUri.AbsoluteUri,
                ["client_id"] = _options.ClientId,
                ["code_verifier"] = _pendingVerifier
            }, cancellationToken);
            try
            {
                ApplyTokens(tokens);
                await LoadCurrentUserAsync(cancellationToken);
                await PersistRefreshTokenAsync();
            }
            catch
            {
                await ClearSessionAsync();
                throw;
            }
            _pendingState = null;
            _pendingVerifier = null;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task LoadCurrentUserAsync(CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _metadata!.UserInfoEndpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                using var errorDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                var errorCode = ReadString(errorDocument.RootElement, "error");
                throw new OidcTokenEndpointException(response.StatusCode, errorCode);
            }
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = document.RootElement;
            var subject = ReadString(root, "sub");
            if (string.IsNullOrWhiteSpace(subject))
            {
                throw new InvalidDataException("The OIDC userinfo response did not include a subject.");
            }

            var name = ReadString(root, "name") ?? ReadString(root, "preferred_username") ?? subject;
            CurrentUser = new AuthenticatedUser(subject, name);
        }

        private async Task<OidcMetadata> LoadMetadataAsync(CancellationToken cancellationToken)
        {
            var metadataUri = new Uri(_options!.Issuer, ".well-known/openid-configuration");
            using var response = await _httpClient.GetAsync(metadataUri, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = document.RootElement;
            var issuer = ReadString(root, "issuer");
            var authorizationEndpoint = ReadEndpoint(root, "authorization_endpoint", _options.Issuer, _options.AllowInsecureHttp);
            var tokenEndpoint = ReadEndpoint(root, "token_endpoint", _options.Issuer, _options.AllowInsecureHttp);
            var userInfoEndpoint = ReadEndpoint(root, "userinfo_endpoint", _options.Issuer, _options.AllowInsecureHttp);
            if (!string.Equals(issuer?.TrimEnd('/'), _options.Issuer.AbsoluteUri.TrimEnd('/'), StringComparison.Ordinal))
            {
                throw new InvalidDataException("The OIDC discovery issuer did not match the configured issuer.");
            }

            return new OidcMetadata(authorizationEndpoint, tokenEndpoint, userInfoEndpoint);
        }

        private async Task<TokenResponse> RequestTokensAsync(Dictionary<string, string> values, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _metadata!.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(values)
            };
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                string? errorCode = null;
                try
                {
                    using var errorDocument = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                    errorCode = ReadString(errorDocument.RootElement, "error");
                }
                catch (JsonException)
                {
                    // The error body is optional; the status code still reaches the caller.
                }

                throw new OidcTokenEndpointException(response.StatusCode, errorCode);
            }

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = document.RootElement;
            var accessToken = ReadString(root, "access_token");
            var expiresIn = root.TryGetProperty("expires_in", out var expiresProperty) && expiresProperty.TryGetInt32(out var expires) ? expires : 300;
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                throw new InvalidDataException("The OIDC token response did not include an access token.");
            }

            return new TokenResponse(accessToken, ReadString(root, "refresh_token"), expiresIn);
        }

        private Uri BuildAuthorizationUri(Uri endpoint, string state, string challenge)
        {
            var query = new Dictionary<string, string>
            {
                ["client_id"] = _options!.ClientId,
                ["redirect_uri"] = _options.RedirectUri.AbsoluteUri,
                ["response_type"] = "code",
                ["scope"] = _options!.Scope,
                ["state"] = state,
                ["code_challenge"] = challenge,
                ["code_challenge_method"] = "S256"
            };
            var separator = string.IsNullOrEmpty(endpoint.Query) ? "?" : "&";
            return new Uri(endpoint.AbsoluteUri + separator + string.Join("&", query.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}")));
        }

        private void ApplyTokens(TokenResponse tokens)
        {
            _accessToken = tokens.AccessToken;
            _refreshToken = tokens.RefreshToken ?? _refreshToken;
            _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(tokens.ExpiresInSeconds, 30));
        }

        private async Task ClearSessionAsync()
        {
            ResetTokens();
            await ClearStoredSessionAsync();
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ResetTokens()
        {
            _accessToken = null;
            _refreshToken = null;
            _accessTokenExpiresAt = DateTimeOffset.MinValue;
            CurrentUser = null;
        }

        /// <summary>
        /// Restores a previous session by redeeming the refresh token saved in the secure store. Runs at most once.
        /// A rejected token is discarded; a transient failure keeps it for the next launch.
        /// </summary>
        public async Task RestoreSessionAsync(CancellationToken cancellationToken = default)
        {
            if (_options == null || _restoreAttempted || !string.IsNullOrWhiteSpace(_accessToken))
            {
                return;
            }

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                if (_restoreAttempted || !string.IsNullOrWhiteSpace(_accessToken))
                {
                    return;
                }

                _restoreAttempted = true;
                var stored = await _sessionStore.LoadAsync(cancellationToken);
                var refreshToken = ReadStoredRefreshToken(stored);
                if (refreshToken == null)
                {
                    if (stored != null)
                    {
                        await ClearStoredSessionAsync();
                    }

                    return;
                }

                try
                {
                    _metadata ??= await LoadMetadataAsync(cancellationToken);
                    var tokens = await RequestTokensAsync(new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["refresh_token"] = refreshToken,
                        ["client_id"] = _options.ClientId
                    }, cancellationToken);
                    _refreshToken = refreshToken;
                    ApplyTokens(tokens);
                    await LoadCurrentUserAsync(cancellationToken);
                    await PersistRefreshTokenAsync();
                }
                catch (OidcTokenEndpointException exception) when (exception.ErrorCode is "invalid_grant" or "invalid_client")
                {
                    ResetTokens();
                    await ClearStoredSessionAsync();
                    return;
                }
                catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or JsonException)
                {
                    // Offline or provider outage: stay signed out for now but keep the stored token for the next launch.
                    ResetTokens();
                    return;
                }
            }
            finally
            {
                _tokenLock.Release();
            }

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task PersistRefreshTokenAsync()
        {
            if (string.IsNullOrWhiteSpace(_refreshToken) || _options == null)
            {
                return;
            }

            try
            {
                await _sessionStore.SaveAsync(FormatStoredRefreshToken(_refreshToken));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Debug.WriteLine($"Musify could not persist the session: {exception.GetType().Name}");
            }
        }

        private async Task ClearStoredSessionAsync()
        {
            try
            {
                await _sessionStore.ClearAsync();
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Debug.WriteLine($"Musify could not clear the stored session: {exception.GetType().Name}");
            }
        }

        // The issuer and client ID travel with the token so a changed configuration never redeems another registration's token.
        private string FormatStoredRefreshToken(string refreshToken) =>
            string.Join('\n', _options!.Issuer.AbsoluteUri, _options.ClientId, refreshToken);

        private string? ReadStoredRefreshToken(string? stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return null;
            }

            var parts = stored.Split('\n', 3);
            return parts.Length == 3 && parts[0] == _options!.Issuer.AbsoluteUri && parts[1] == _options.ClientId && parts[2].Length > 0
                ? parts[2]
                : null;
        }

        private void EnsureConfigured()
        {
            if (_options == null)
            {
                throw new InvalidOperationException(_configurationError ?? "Configure the public OIDC issuer, client ID, and registered redirect URI to sign in.");
            }
#if ANDROID
            if (!string.Equals(_options.RedirectUri.AbsoluteUri, "com.musify.app://oauth/callback", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Android sign-in requires the registered redirect URI com.musify.app://oauth/callback.");
            }
#endif
        }

        internal static Uri ReadEndpoint(JsonElement root, string propertyName, Uri issuer, bool allowInsecureHttp)
        {
            var value = ReadString(root, propertyName);
            if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint) ||
                (endpoint.Scheme != Uri.UriSchemeHttps &&
                    !(endpoint.Scheme == Uri.UriSchemeHttp &&
                        (allowInsecureHttp ? IsSameAuthority(endpoint, issuer) && issuer.Scheme == Uri.UriSchemeHttp : endpoint.IsLoopback))) ||
                !string.IsNullOrEmpty(endpoint.UserInfo))
            {
                throw new InvalidDataException($"OIDC discovery returned an invalid {propertyName}.");
            }

            return endpoint;
        }

        private static bool IsSameAuthority(Uri endpoint, Uri issuer) =>
            string.Equals(endpoint.Authority, issuer.Authority, StringComparison.OrdinalIgnoreCase);

        private static string? ReadString(JsonElement root, string propertyName) =>
            root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;

        private static string CreateRandomValue() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        private static string Base64UrlEncode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static Dictionary<string, string> ParseQuery(string query) => query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => segment.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => Uri.UnescapeDataString(parts[0]), parts => Uri.UnescapeDataString(parts[1]), StringComparer.Ordinal);

        private static bool SameRedirect(Uri callbackUri, Uri redirectUri) =>
            string.Equals(callbackUri.Scheme, redirectUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(callbackUri.Host, redirectUri.Host, StringComparison.OrdinalIgnoreCase) &&
            callbackUri.Port == redirectUri.Port &&
            string.Equals(callbackUri.AbsolutePath.TrimEnd('/'), redirectUri.AbsolutePath.TrimEnd('/'), StringComparison.Ordinal);

        private sealed record OidcMetadata(Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri UserInfoEndpoint);
        private sealed record TokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);
        private sealed class OidcTokenEndpointException(HttpStatusCode statusCode, string? errorCode)
            : HttpRequestException($"The OIDC token endpoint returned HTTP {(int)statusCode}.", null, statusCode)
        {
            public string? ErrorCode { get; } = errorCode;
        }
    }
}
