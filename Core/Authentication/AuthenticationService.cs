using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Authentication
{
    public sealed class AuthenticationService : IAuthenticationSession, IDisposable
    {
        static readonly TimeSpan _callbackTimeout = TimeSpan.FromMinutes(5);

        static readonly TimeSpan _tokenRefreshMargin = TimeSpan.FromMinutes(1);

        static readonly TimeSpan _offlineRefreshBackoff = TimeSpan.FromSeconds(15);

        const int MinimumTokenLifetimeSeconds = 30;

        readonly NativeAuthOptions _options;

        readonly ILogger<AuthenticationService> _logger;

        readonly IAuthenticationRedirectFlow _redirectFlow;

        readonly OidcDiscovery _discovery;

        readonly AuthorizationCallback _authorizationCallback;

        readonly RefreshTokenStore _refreshTokenStore;

        readonly TokenEndpointClient _tokenEndpoint;

        readonly UserInfoClient _userInfo;

        readonly ILastUserStore _lastUsers;

        readonly TimeProvider _timeProvider;

        readonly SemaphoreSlim _tokenLock = new SemaphoreSlim(1, 1);

        bool _restoreAttempted;

        bool _isOfflineSession;

        DateTimeOffset _nextOfflineRefresh;

        OidcMetadata? _metadata;

        string? _accessToken;

        string? _refreshToken;

        DateTimeOffset _accessTokenExpiresAt;

        PkceRequest? _pendingRequest;

        public AuthenticationService(
            NativeAuthOptions options,
            OidcDiscovery discovery,
            AuthorizationCallback authorizationCallback,
            RefreshTokenStore refreshTokenStore,
            TokenEndpointClient tokenEndpoint,
            UserInfoClient userInfo,
            ILastUserStore lastUsers,
            IAuthenticationRedirectFlow redirectFlow,
            TimeProvider timeProvider,
            ILogger<AuthenticationService> logger)
        {
            _timeProvider = timeProvider;
            _discovery = discovery;
            _authorizationCallback = authorizationCallback;
            _refreshTokenStore = refreshTokenStore;
            _tokenEndpoint = tokenEndpoint;
            _userInfo = userInfo;
            _lastUsers = lastUsers;
            _redirectFlow = redirectFlow;
            _options = options;
            _logger = logger;
        }

        public void Dispose() => _tokenLock.Dispose();

        public AuthenticatedUser? CurrentUser { get; private set; }

        public bool IsConfigured => true;

        public bool IsOfflineSession => _isOfflineSession;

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
                await _lastUsers.ClearAsync(cancellationToken);
            }
            finally
            {
                _tokenLock.Release();
            }

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_accessToken) && !_isOfflineSession)
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(_accessToken)
                && _accessTokenExpiresAt > _timeProvider.GetUtcNow().Add(_tokenRefreshMargin))
            {
                return _accessToken;
            }

            if (_isOfflineSession && _timeProvider.GetUtcNow() < _nextOfflineRefresh)
            {
                return null;
            }

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                if (!string.IsNullOrWhiteSpace(_accessToken)
                    && _accessTokenExpiresAt > _timeProvider.GetUtcNow().Add(_tokenRefreshMargin))
                {
                    return _accessToken;
                }

                if (string.IsNullOrWhiteSpace(_accessToken) && !_isOfflineSession)
                {
                    return null;
                }

                if (_isOfflineSession && _timeProvider.GetUtcNow() < _nextOfflineRefresh)
                {
                    return null;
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
                await LeaveOfflineSessionAsync(cancellationToken);

                return _accessToken;
            }
            catch (OidcTokenEndpointException exception) when (exception.ErrorCode == OidcErrorCodes.InvalidGrant)
            {
                await ClearSessionAsync(cancellationToken);
                return null;
            }
            catch (Exception exception) when (CurrentUser != null && IsConnectivityFailure(exception, cancellationToken))
            {
                EnterOfflineSession(exception);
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
                    await _lastUsers.SaveAsync(CurrentUser, cancellationToken);
                }
                catch (OidcTokenEndpointException exception)
                    when (exception.ErrorCode == OidcErrorCodes.InvalidGrant
                        || exception.ErrorCode == OidcErrorCodes.InvalidClient)
                {
                    ResetTokens();
                    await _refreshTokenStore.ClearAsync(cancellationToken);
                    return;
                }
                catch (Exception exception) when (IsConnectivityFailure(exception, cancellationToken))
                {
                    ResetTokens();
                    var lastUser = await _lastUsers.LoadAsync(cancellationToken);
                    if (lastUser == null)
                    {
                        _logger.LogWarning(exception, "The stored sign-in could not be restored.");
                        return;
                    }

                    _refreshToken = refreshToken;
                    CurrentUser = lastUser;
                    EnterOfflineSession(exception);
                }
                catch (Exception exception)
                    when (exception is InvalidDataException || exception is JsonException)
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

            if (pending == null || !_authorizationCallback.IsRedirect(callbackUri))
            {
                throw new InvalidOperationException("The OIDC callback does not match the pending sign-in request.");
            }

            var code = _authorizationCallback.ReadAuthorizationCode(callbackUri, pending.State);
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
                await _lastUsers.SaveAsync(CurrentUser, cancellationToken);
            }
            catch
            {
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
            await _lastUsers.ClearAsync(cancellationToken);

            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        static bool IsConnectivityFailure(Exception exception, CancellationToken cancellationToken) =>
            !cancellationToken.IsCancellationRequested
            && (exception is HttpRequestException || exception is TaskCanceledException);

        void EnterOfflineSession(Exception exception)
        {
            _logger.LogWarning(exception, "The sign-in service is unreachable; continuing with the last known user.");
            _accessToken = null;
            _accessTokenExpiresAt = DateTimeOffset.MinValue;
            _isOfflineSession = true;
            _nextOfflineRefresh = _timeProvider.GetUtcNow().Add(_offlineRefreshBackoff);
        }

        async Task LeaveOfflineSessionAsync(CancellationToken cancellationToken)
        {
            if (!_isOfflineSession || _metadata == null || string.IsNullOrWhiteSpace(_accessToken))
                return;

            _isOfflineSession = false;

            try
            {
                var user = await _userInfo.GetCurrentUserAsync(_metadata.UserInfoEndpoint, _accessToken, cancellationToken);
                if (user.Id != CurrentUser?.Id)
                    return;

                CurrentUser = user;
                await _lastUsers.SaveAsync(user, cancellationToken);
            }
            catch (Exception exception) when (IsConnectivityFailure(exception, cancellationToken))
            {
                _logger.LogWarning(exception, "The user profile could not be refreshed after reconnecting.");
            }
        }

        void ResetTokens()
        {
            _isOfflineSession = false;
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
