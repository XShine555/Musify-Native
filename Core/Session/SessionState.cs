using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Session
{
    public sealed class SessionState : IDisposable
    {
        readonly Lock _sync = new Lock();

        readonly IAuthenticationSession _authentication;

        readonly ILogger<SessionState> _logger;

        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        CancellationTokenSource _accountScope;

        AuthenticatedUser? _currentUser;

        long _generation;

        bool _disposed;

        public SessionState(IAuthenticationSession authentication, ILogger<SessionState> logger)
        {
            _authentication = authentication;
            _logger = logger;
            _accountScope = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _authentication.CurrentUserChanged += OnCurrentUserChanged;
            lock (_sync)
            {
                _currentUser = _authentication.CurrentUser;
            }
        }

        public AuthenticatedUser? CurrentUser
        {
            get
            {
                lock (_sync)
                    return _currentUser;
            }
        }

        public bool IsSignedIn => CurrentUser != null;

        public string? AccountId
        {
            get
            {
                lock (_sync)
                    return _currentUser?.Id;
            }
        }

        public long Generation
        {
            get
            {
                lock (_sync)
                    return _generation;
            }
        }

        public bool IsConfigured => _authentication.IsConfigured;

        public string AccountName => CurrentUser?.Name ?? (IsConfigured ? UiText.NotSignedIn : UiText.SignInUnavailable);

        public event Action<SessionChange>? Changed;

        public SessionLease Capture(AuthRequirement authentication, CancellationToken cancellationToken)
        {
            var isSignInRequired = authentication.IsSignInRequired();

            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (isSignInRequired && _currentUser == null)
                    throw new SignInRequiredException();

                var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _accountScope.Token);
                return new SessionLease(this, _currentUser, _generation, cancellation, cancellationToken);
            }
        }

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            await _authentication.SignInAsync(transition.Token);

            transition.Token.ThrowIfCancellationRequested();
        }

        public async Task RestoreSessionAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            await _authentication.RestoreSessionAsync(transition.Token);

            transition.Token.ThrowIfCancellationRequested();
        }

        public async Task SignOutAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            await _authentication.SignOutAsync(transition.Token);

            transition.Token.ThrowIfCancellationRequested();
        }

        internal bool IsCurrent(SessionLease lease)
        {
            if (!ReferenceEquals(lease.Owner, this)
                || lease.IsDisposed
                || lease.CallerToken.IsCancellationRequested
                || lease.Token.IsCancellationRequested)
            {
                return false;
            }

            lock (_sync)
            {
                return !_disposed
                    && lease.Generation == _generation
                    && string.Equals(lease.UserId, _currentUser?.Id, StringComparison.Ordinal);
            }
        }

        public void Dispose()
        {
            CancellationTokenSource accountScope;
            lock (_sync)
            {
                if (_disposed)
                    return;

                _disposed = true;
                accountScope = _accountScope;
            }

            _authentication.CurrentUserChanged -= OnCurrentUserChanged;

            CancelAndDispose(accountScope);
            CancelAndDispose(_lifetime);
        }

        CancellationTokenSource CreateTransitionCancellation(CancellationToken callerToken)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                return CancellationTokenSource.CreateLinkedTokenSource(callerToken, _lifetime.Token);
            }
        }

        void OnCurrentUserChanged(object? sender, EventArgs eventArgs)
        {
            CancellationTokenSource previousScope;
            SessionChange change;
            lock (_sync)
            {
                if (_disposed)
                    return;

                var previousAccountId = _currentUser?.Id;
                previousScope = _accountScope;
                _currentUser = _authentication.CurrentUser;
                _generation = checked(_generation + 1);
                _accountScope = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);

                var accountId = _currentUser?.Id;
                change = new SessionChange(
                    previousAccountId,
                    accountId,
                    _currentUser,
                    _generation,
                    !string.Equals(previousAccountId, accountId, StringComparison.Ordinal));
            }

            CancelAndDispose(previousScope);
            lock (_sync)
            {
                if (_disposed)
                    return;
            }

            RaiseChanged(change);
        }

        void RaiseChanged(SessionChange change)
        {
            var handlers = Changed;
            if (handlers == null)
                return;

            foreach (Action<SessionChange> handler in handlers.GetInvocationList())
            {
                lock (_sync)
                {
                    if (_disposed)
                        return;
                }

                try
                {
                    handler(change);
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "A session change observer failed.");
                }
            }
        }

        void CancelAndDispose(CancellationTokenSource source)
        {
            try
            {
                source.Cancel();
            }
            catch (AggregateException exception)
            {
                _logger.LogError(exception, "A session cancellation callback failed.");
            }
            finally
            {
                source.Dispose();
            }
        }
    }
}
