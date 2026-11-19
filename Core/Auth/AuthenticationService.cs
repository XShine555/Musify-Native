using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Auth
{
    /// <summary>Signs the user in with OIDC and PKCE, keeps the access token current, and restores a saved session.</summary>
    public sealed class AuthenticationService : IAuthenticationSession, IDisposable
    {
        static readonly TimeSpan _callbackTimeout = TimeSpan.FromMinutes(5);

        static readonly TimeSpan _tokenRefreshMargin = TimeSpan.FromMinutes(1);

        const int MinimumTokenLifetimeSeconds = 30;

        readonly HttpClient _httpClient;

        readonly NativeAuthOptions? _options;

        readonly string? _configurationError;

        readonly IAuthenticationRedirectFlow? _redirectFlow;

        readonly RefreshTokenStore _refreshTokenStore;

        readonly TokenEndpointClient _tokenEndpoint;

        readonly UserInfoClient _userInfo;

        readonly TimeProvider _timeProvider;

        readonly SemaphoreSlim _tokenLock = new SemaphoreSlim(1, 1);

        bool _restoreAttempted;

        OidcMetadata? _metadata;

        string? _accessToken;

        string? _refreshToken;

        DateTimeOffset _accessTokenExpiresAt;

        PkceRequest? _pendingRequest;

        public AuthenticationService(
            HttpClient httpClient,
            NativeAuthOptions? options,
            ISecureSessionStore? sessionStore,
            IAuthenticationRedirectFlow? redirectFlow,
            TimeProvider timeProvider,
            ILogger<AuthenticationService> logger)
        {
            _httpClient = httpClient;
            _timeProvider = timeProvider;
            _refreshTokenStore = new RefreshTokenStore(sessionStore ?? new NullSessionStore(), logger);
            _tokenEndpoint = new TokenEndpointClient(httpClient);
            _userInfo = new UserInfoClient(httpClient);
            _redirectFlow = redirectFlow;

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

        public void Dispose() => _tokenLock.Dispose();

        public AuthenticatedUser? CurrentUser { get; private set; }

        public bool IsConfigured => _options != null;

        public event EventHandler? CurrentUserChanged;

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            EnsureConfigured();

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                _metadata ??= await OidcDiscovery.LoadAsync(_httpClient, _options!, cancellationToken);

                var pending = PkceRequest.Create();
                _pendingRequest = pending;
                var authorizeUri = pending.BuildAuthorizationUri(_metadata.AuthorizationEndpoint, _options!);

                await LaunchBrowserAndWaitForCallbackAsync(authorizeUri, cancellationToken);
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        public async Task SignOutAsync(CancellationToken cancellationToken)
        {
            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                ResetTokens();
                _pendingRequest = null;

                await _refreshTokenStore.ClearAsync();
            }
            finally
            {
                _tokenLock.Release();
            }

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (_options == null || string.IsNullOrWhiteSpace(_accessToken))
            {
                return null;
            }

            if (_accessTokenExpiresAt > _timeProvider.GetUtcNow().Add(_tokenRefreshMargin))
            {
                return _accessToken;
            }

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                if (_accessTokenExpiresAt > _timeProvider.GetUtcNow().Add(_tokenRefreshMargin))
                {
                    return _accessToken;
                }

                if (string.IsNullOrWhiteSpace(_refreshToken))
                {
                    await ClearSessionAsync();
                    return null;
                }

                _metadata ??= await OidcDiscovery.LoadAsync(_httpClient, _options, cancellationToken);
                var refreshed = await _tokenEndpoint.RequestAsync(_metadata.TokenEndpoint, new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = _refreshToken,
                    ["client_id"] = _options.ClientId
                }, cancellationToken);

                ApplyTokens(refreshed);
                await PersistRefreshTokenAsync();

                return _accessToken;
            }
            catch (OidcTokenEndpointException exception) when (exception.ErrorCode == OidcErrorCodes.InvalidGrant)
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

        /// <summary>
        /// Restores a previous session by redeeming the refresh token saved in the secure store. Runs at most once.
        /// A rejected token is discarded; a transient failure keeps it for the next launch.
        /// </summary>
        public async Task RestoreSessionAsync(CancellationToken cancellationToken)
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

                var stored = await _refreshTokenStore.LoadAsync(cancellationToken);
                var refreshToken = RefreshTokenStore.ReadRefreshToken(stored, _options);

                if (refreshToken == null)
                {
                    if (stored != null)
                    {
                        await _refreshTokenStore.ClearAsync();
                    }

                    return;
                }

                try
                {
                    _metadata ??= await OidcDiscovery.LoadAsync(_httpClient, _options, cancellationToken);
                    var tokens = await _tokenEndpoint.RequestAsync(_metadata.TokenEndpoint, new Dictionary<string, string>
                    {
                        ["grant_type"] = "refresh_token",
                        ["refresh_token"] = refreshToken,
                        ["client_id"] = _options.ClientId
                    }, cancellationToken);

                    _refreshToken = refreshToken;
                    ApplyTokens(tokens);

                    CurrentUser = await _userInfo.GetCurrentUserAsync(
                        _metadata.UserInfoEndpoint,
                        tokens.AccessToken,
                        cancellationToken);
                    await PersistRefreshTokenAsync();
                }
                catch (OidcTokenEndpointException exception)
                    when (exception.ErrorCode == OidcErrorCodes.InvalidGrant
                        || exception.ErrorCode == OidcErrorCodes.InvalidClient)
                {
                    ResetTokens();
                    await _refreshTokenStore.ClearAsync();
                    return;
                }
                catch (Exception exception)
                    when (exception is HttpRequestException
                        || exception is InvalidDataException
                        || exception is JsonException)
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

        async Task LaunchBrowserAndWaitForCallbackAsync(Uri authorizeUri, CancellationToken cancellationToken)
        {
            var redirectFlow = _redirectFlow
                ?? throw new InvalidOperationException("An authentication redirect flow is not configured.");

            var callbackUri = await redirectFlow.WaitForCallbackAsync(
                authorizeUri,
                _options!.RedirectUri,
                _callbackTimeout,
                cancellationToken);
            await CompleteSignInAsync(callbackUri, cancellationToken);
        }

        async Task CompleteSignInAsync(Uri callbackUri, CancellationToken cancellationToken)
        {
            var pending = _pendingRequest;

            if (pending == null || !AuthorizationCallback.IsRedirect(callbackUri, _options!.RedirectUri))
            {
                throw new InvalidOperationException("The OIDC callback does not match the pending sign-in request.");
            }

            var code = AuthorizationCallback.ReadAuthorizationCode(callbackUri, pending.State);
            _metadata ??= await OidcDiscovery.LoadAsync(_httpClient, _options!, cancellationToken);
            var tokens = await _tokenEndpoint.RequestAsync(_metadata.TokenEndpoint, new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _options!.RedirectUri.AbsoluteUri,
                ["client_id"] = _options.ClientId,
                ["code_verifier"] = pending.CodeVerifier
            }, cancellationToken);

            try
            {
                ApplyTokens(tokens);

                CurrentUser = await _userInfo.GetCurrentUserAsync(
                    _metadata.UserInfoEndpoint,
                    tokens.AccessToken,
                    cancellationToken);
                await PersistRefreshTokenAsync();
            }
            catch
            {
                await ClearSessionAsync();
                throw;
            }

            _pendingRequest = null;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        void ApplyTokens(TokenResponse tokens)
        {
            _accessToken = tokens.AccessToken;
            _refreshToken = tokens.RefreshToken ?? _refreshToken;
            _accessTokenExpiresAt = _timeProvider.GetUtcNow().AddSeconds(
                Math.Max(tokens.ExpiresInSeconds, MinimumTokenLifetimeSeconds));
        }

        async Task ClearSessionAsync()
        {
            ResetTokens();
            await _refreshTokenStore.ClearAsync();

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        void ResetTokens()
        {
            _accessToken = null;
            _refreshToken = null;
            _accessTokenExpiresAt = DateTimeOffset.MinValue;
            CurrentUser = null;
        }

        async Task PersistRefreshTokenAsync()
        {
            if (string.IsNullOrWhiteSpace(_refreshToken) || _options == null)
            {
                return;
            }

            await _refreshTokenStore.SaveAsync(_refreshToken, _options);
        }

        void EnsureConfigured()
        {
            if (_options == null)
            {
                throw new InvalidOperationException(
                    _configurationError ?? "Configure the public OIDC issuer, client ID, and registered redirect URI to sign in.");
            }

            if (_redirectFlow == null)
            {
                throw new InvalidOperationException("An authentication redirect flow is not configured.");
            }

            _redirectFlow.ValidateRedirectUri(_options.RedirectUri);
        }
    }
}
