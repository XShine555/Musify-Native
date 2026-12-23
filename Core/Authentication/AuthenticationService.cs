using System.Text.Json;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Authentication
{
    public sealed class AuthenticationService : IAuthenticationSession, IDisposable
    {
        const int MinimumTokenLifetimeSeconds = 30;

        static readonly TimeSpan _callbackTimeout = TimeSpan.FromMinutes(5);

        static readonly TimeSpan _tokenRefreshMargin = TimeSpan.FromMinutes(1);

        static readonly TimeSpan _offlineRefreshBackoff = TimeSpan.FromSeconds(15);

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

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        bool _restoreAttempted;

        bool _isDisposed;

        DateTimeOffset _nextOfflineRefresh;

        OidcMetadata? _metadata;

        IssuedAccessToken? _accessToken;

        string? _refreshToken;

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

        public event EventHandler? CurrentUserChanged;

        public AuthenticatedUser? CurrentUser { get; private set; }

        public bool IsConfigured => true;

        public bool IsOfflineSession { get; private set; }

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            _redirectFlow.ValidateRedirectUri(_options.RedirectUri);

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                var metadata = await LoadMetadataAsync(cancellationToken);
                var request = PkceRequest.Create();
                var callbackUri = await _redirectFlow.WaitForCallbackAsync(
                    request.BuildAuthorizationUri(metadata.AuthorizationEndpoint, _options),
                    _options.RedirectUri,
                    _callbackTimeout,
                    cancellationToken);

                await CompleteSignInAsync(metadata, request, callbackUri, cancellationToken);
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
                await ForgetSessionAsync(cancellationToken);
            }
            finally
            {
                _tokenLock.Release();
            }

            RaiseCurrentUserChanged();
        }

        public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (!IsRefreshDue)
                return ReadUsableAccessToken();

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                return IsRefreshDue ? await RefreshAccessTokenAsync(cancellationToken) : ReadUsableAccessToken();
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        public async Task RestoreSessionAsync(CancellationToken cancellationToken)
        {
            if (_restoreAttempted || _accessToken != null)
                return;

            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                if (_restoreAttempted || _accessToken != null)
                    return;

                _restoreAttempted = true;
                if (!await TryRestoreStoredSessionAsync(cancellationToken))
                    return;
            }
            finally
            {
                _tokenLock.Release();
            }

            RaiseCurrentUserChanged();
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _lifetime.Cancel();
            _lifetime.Dispose();
            _tokenLock.Dispose();
        }

        bool IsRefreshDue
        {
            get
            {
                if (IsOfflineSession)
                    return _timeProvider.GetUtcNow() >= _nextOfflineRefresh;

                return _accessToken != null && ReadUsableAccessToken() == null;
            }
        }

        static bool IsConnectivityFailure(Exception exception, CancellationToken cancellationToken) =>
            !cancellationToken.IsCancellationRequested
            && (exception is HttpRequestException || exception is TaskCanceledException);

        string? ReadUsableAccessToken()
        {
            var accessToken = _accessToken;

            return accessToken != null && accessToken.ExpiresAt > _timeProvider.GetUtcNow().Add(_tokenRefreshMargin)
                ? accessToken.Value
                : null;
        }

        async Task<OidcMetadata> LoadMetadataAsync(CancellationToken cancellationToken) =>
            _metadata ??= await _discovery.LoadAsync(cancellationToken);

        async Task CompleteSignInAsync(
            OidcMetadata metadata,
            PkceRequest request,
            Uri callbackUri,
            CancellationToken cancellationToken)
        {
            if (!_authorizationCallback.IsRedirect(callbackUri))
                throw new InvalidOperationException("The OIDC callback does not match the pending sign-in request.");

            var code = _authorizationCallback.ReadAuthorizationCode(callbackUri, request.State);
            var tokens = await _tokenEndpoint.RedeemAuthorizationCodeAsync(
                metadata.TokenEndpoint,
                code,
                request.CodeVerifier,
                cancellationToken);

            try
            {
                await ApplyTokensAsync(tokens, cancellationToken);
                await LoadCurrentUserAsync(metadata, tokens.AccessToken, cancellationToken);
            }
            catch
            {
                await ClearSessionAsync(CancellationToken.None);
                throw;
            }

            RaiseCurrentUserChanged();
        }

        async Task<bool> TryRestoreStoredSessionAsync(CancellationToken cancellationToken)
        {
            var stored = await _refreshTokenStore.LoadAsync(cancellationToken);
            if (stored == null)
                return false;

            if (!_refreshTokenStore.TryGetRefreshToken(stored, out var refreshToken))
            {
                await _refreshTokenStore.ClearAsync(cancellationToken);
                return false;
            }

            _refreshToken = refreshToken;

            try
            {
                var metadata = await LoadMetadataAsync(cancellationToken);
                var tokens = await RedeemRotatingRefreshTokenAsync(metadata, refreshToken);
                await LoadCurrentUserAsync(metadata, tokens.AccessToken, cancellationToken);

                return true;
            }
            catch (OidcTokenEndpointException exception) when (exception.IsSessionRejected)
            {
                ResetTokens();
                await _refreshTokenStore.ClearAsync(cancellationToken);

                return false;
            }
            catch (Exception exception) when (IsConnectivityFailure(exception, cancellationToken))
            {
                return await TryContinueOfflineAsync(exception, cancellationToken);
            }
            catch (Exception exception) when (exception is InvalidDataException || exception is JsonException)
            {
                _logger.LogWarning(exception, "The stored sign-in could not be restored and was cleared.");
                ResetTokens();

                return false;
            }
        }

        async Task<bool> TryContinueOfflineAsync(Exception exception, CancellationToken cancellationToken)
        {
            var lastUser = await _lastUsers.LoadAsync(cancellationToken);
            if (lastUser == null)
            {
                _logger.LogWarning(exception, "The stored sign-in could not be restored.");
                ResetTokens();

                return false;
            }

            CurrentUser = lastUser;
            EnterOfflineSession(exception);

            return true;
        }

        async Task<string?> RefreshAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_refreshToken))
            {
                await ClearSessionAsync(cancellationToken);
                return null;
            }

            try
            {
                var metadata = await LoadMetadataAsync(cancellationToken);
                var tokens = await RedeemRotatingRefreshTokenAsync(metadata, _refreshToken);
                await LeaveOfflineSessionAsync(metadata, tokens.AccessToken, cancellationToken);

                return tokens.AccessToken;
            }
            catch (OidcTokenEndpointException exception) when (exception.IsSessionRejected)
            {
                await ClearSessionAsync(cancellationToken);
                return null;
            }
            catch (Exception exception) when (CurrentUser != null && IsConnectivityFailure(exception, cancellationToken))
            {
                EnterOfflineSession(exception);
                return null;
            }
        }

        async Task<TokenResponse> RedeemRotatingRefreshTokenAsync(OidcMetadata metadata, string refreshToken)
        {
            var tokens = await _tokenEndpoint.RedeemRefreshTokenAsync(metadata.TokenEndpoint, refreshToken, _lifetime.Token);
            await ApplyTokensAsync(tokens, _lifetime.Token);

            return tokens;
        }

        async Task ApplyTokensAsync(TokenResponse tokens, CancellationToken cancellationToken)
        {
            var lifetimeSeconds = Math.Max(tokens.ExpiresInSeconds, MinimumTokenLifetimeSeconds);
            _accessToken = new IssuedAccessToken(
                tokens.AccessToken,
                _timeProvider.GetUtcNow().AddSeconds(lifetimeSeconds));

            if (string.IsNullOrWhiteSpace(tokens.RefreshToken))
                return;

            _refreshToken = tokens.RefreshToken;
            await _refreshTokenStore.SaveAsync(tokens.RefreshToken, cancellationToken);
        }

        async Task LoadCurrentUserAsync(OidcMetadata metadata, string accessToken, CancellationToken cancellationToken)
        {
            var user = await _userInfo.GetCurrentUserAsync(metadata.UserInfoEndpoint, accessToken, cancellationToken);
            CurrentUser = user;
            await _lastUsers.SaveAsync(user, cancellationToken);
        }

        void EnterOfflineSession(Exception exception)
        {
            _logger.LogWarning(exception, "The sign-in service is unreachable; continuing with the last known user.");
            _accessToken = null;
            IsOfflineSession = true;
            _nextOfflineRefresh = _timeProvider.GetUtcNow().Add(_offlineRefreshBackoff);
        }

        async Task LeaveOfflineSessionAsync(
            OidcMetadata metadata,
            string accessToken,
            CancellationToken cancellationToken)
        {
            if (!IsOfflineSession)
                return;

            IsOfflineSession = false;

            try
            {
                await LoadCurrentUserAsync(metadata, accessToken, cancellationToken);
            }
            catch (Exception exception) when (IsConnectivityFailure(exception, cancellationToken))
            {
                _logger.LogWarning(exception, "The user profile could not be refreshed after reconnecting.");
            }
        }

        async Task ClearSessionAsync(CancellationToken cancellationToken)
        {
            await ForgetSessionAsync(cancellationToken);
            RaiseCurrentUserChanged();
        }

        async Task ForgetSessionAsync(CancellationToken cancellationToken)
        {
            ResetTokens();
            await _refreshTokenStore.ClearAsync(cancellationToken);
            await _lastUsers.ClearAsync(cancellationToken);
        }

        void ResetTokens()
        {
            IsOfflineSession = false;
            _accessToken = null;
            _refreshToken = null;
            CurrentUser = null;
        }

        void RaiseCurrentUserChanged() => CurrentUserChanged?.Invoke(this, EventArgs.Empty);
    }
}
