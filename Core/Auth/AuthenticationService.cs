using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Auth
{
    public sealed class AuthenticationService : IAuthenticationSession, IDisposable
    {
        static readonly TimeSpan _callbackTimeout = TimeSpan.FromMinutes(5);

        static readonly TimeSpan _tokenRefreshMargin = TimeSpan.FromMinutes(1);

        const int MinimumTokenLifetimeSeconds = 30;

        readonly NativeAuthOptions _options;

        readonly ILogger<AuthenticationService> _logger;

        readonly IAuthenticationRedirectFlow _redirectFlow;

        readonly OidcDiscovery _discovery;

        readonly AuthorizationCallBack _authorizationCallBack;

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
            NativeAuthOptions options,
            OidcDiscovery discovery,
            AuthorizationCallBack authorizationCallBack,
            RefreshTokenStore refreshTokenStore,
            TokenEndpointClient tokenEndpoint,
            UserInfoClient userInfo,
            IAuthenticationRedirectFlow redirectFlow,
            TimeProvider timeProvider,
            ILogger<AuthenticationService> logger)
        {
            _timeProvider = timeProvider;
            _discovery = discovery;
            _authorizationCallBack = authorizationCallBack;
            _refreshTokenStore = refreshTokenStore;
            _tokenEndpoint = tokenEndpoint;
            _userInfo = userInfo;
            _redirectFlow = redirectFlow;
            _options = options;
            _logger = logger;
        }

        public void Dispose() => _tokenLock.Dispose();

        public AuthenticatedUser? CurrentUser { get; private set; }

        public bool IsConfigured => true;

        public event EventHandler? CurrentUserChanged;

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            _redirectFlow.ValidateRedirectUri(_options.RedirectUri);

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                _metadata ??= await _discovery.LoadAsync(cancellationToken);

                var pending = PkceRequest.Create();
                _pendingRequest = pending;
                var authorizeUri = pending.BuildAuthorizationUri(_metadata.AuthorizationEndpoint, _options);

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

                await _refreshTokenStore.ClearAsync(cancellationToken);
            }
            finally
            {
                _tokenLock.Release();
            }

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_accessToken))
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
                    await ClearSessionAsync(cancellationToken);
                    return null;
                }

                _metadata ??= await _discovery.LoadAsync(cancellationToken);
                var refreshed = await _tokenEndpoint.RequestAsync(_metadata.TokenEndpoint, new Dictionary<string, string>
                {
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = _refreshToken,
                    ["client_id"] = _options.ClientId
                }, cancellationToken);

                ApplyTokens(refreshed);
                await PersistRefreshTokenAsync(cancellationToken);

                return _accessToken;
            }
            catch (OidcTokenEndpointException exception) when (exception.ErrorCode == OidcErrorCodes.InvalidGrant)
            {
                await ClearSessionAsync(cancellationToken);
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

        public async Task RestoreSessionAsync(CancellationToken cancellationToken)
        {
            if (_restoreAttempted || !string.IsNullOrWhiteSpace(_accessToken))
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

                if (stored == null)
                    return;

                if (!_refreshTokenStore.TryGetRefreshToken(stored, out var refreshToken))
                {
                    await _refreshTokenStore.ClearAsync(cancellationToken);
                    return;
                }

                try
                {
                    _metadata ??= await _discovery.LoadAsync(cancellationToken);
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
                    await PersistRefreshTokenAsync(cancellationToken);
                }
                catch (OidcTokenEndpointException exception)
                    when (exception.ErrorCode == OidcErrorCodes.InvalidGrant
                        || exception.ErrorCode == OidcErrorCodes.InvalidClient)
                {
                    ResetTokens();
                    await _refreshTokenStore.ClearAsync(cancellationToken);
                    return;
                }
                catch (Exception exception)
                    when (exception is HttpRequestException
                        || exception is InvalidDataException
                        || exception is JsonException)
                {
                    _logger.LogWarning(exception, "The stored sign-in could not be restored and was cleared.");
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
            var callbackUri = await _redirectFlow.WaitForCallbackAsync(
                authorizeUri,
                _options.RedirectUri,
                _callbackTimeout,
                cancellationToken);
            await CompleteSignInAsync(callbackUri, cancellationToken);
        }

        async Task CompleteSignInAsync(Uri callbackUri, CancellationToken cancellationToken)
        {
            var pending = _pendingRequest;

            if (pending == null || !_authorizationCallBack.IsRedirect(callbackUri))
            {
                throw new InvalidOperationException("The OIDC callback does not match the pending sign-in request.");
            }

            var code = _authorizationCallBack.ReadAuthorizationCode(callbackUri, pending.State);
            _metadata ??= await _discovery.LoadAsync(cancellationToken);
            var tokens = await _tokenEndpoint.RequestAsync(_metadata.TokenEndpoint, new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _options.RedirectUri.AbsoluteUri,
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
                await PersistRefreshTokenAsync(cancellationToken);
            }
            catch
            {
                // The failure can be a cancellation, and the half-applied session must still be cleared.
                await ClearSessionAsync(CancellationToken.None);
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

        async Task ClearSessionAsync(CancellationToken cancellationToken)
        {
            ResetTokens();
            await _refreshTokenStore.ClearAsync(cancellationToken);

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        void ResetTokens()
        {
            _accessToken = null;
            _refreshToken = null;
            _accessTokenExpiresAt = DateTimeOffset.MinValue;
            CurrentUser = null;
        }

        async Task PersistRefreshTokenAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_refreshToken))
            {
                return;
            }

            await _refreshTokenStore.SaveAsync(_refreshToken, cancellationToken);
        }
    }
}
