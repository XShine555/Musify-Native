using System.Diagnostics;
using Native.Core.Models.Users;
using Native.Core.Services.Session;

namespace Native.Core.State.Session
{
    public sealed class SessionState : IDisposable
    {
        private readonly object _sync = new();

        private readonly IAuthenticationSession? _authentication;

        private readonly CancellationTokenSource _lifetime = new();

        private CancellationTokenSource _accountScope;

        private AuthenticatedUser? _currentUser;

        private long _generation;

        private bool _disposed;

        public SessionState(IAuthenticationSession? authentication)
        {
            _authentication = authentication;
            _accountScope = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);

            if (_authentication is not null)
            {
                _authentication.CurrentUserChanged += OnCurrentUserChanged;
                lock (_sync)
                {
                    _currentUser = _authentication.CurrentUser;
                }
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

        public bool IsConfigured => _authentication?.IsConfigured == true;

        public event Action<SessionChange>? Changed;

        public SessionLease Capture(CancellationToken cancellationToken, bool requireSignedIn)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (requireSignedIn && _currentUser is null)
                {
                    throw new InvalidOperationException("A signed-in account is required for this operation.");
                }

                var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _accountScope.Token);
                return new SessionLease(this, _currentUser, _generation, cancellationToken, cancellation);
            }
        }

        public async Task SignInAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            if (_authentication is not null)
            {
                await _authentication.SignInAsync(transition.Token).ConfigureAwait(false);
            }

            transition.Token.ThrowIfCancellationRequested();
        }

        public async Task RestoreSessionAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            if (_authentication is not null)
            {
                await _authentication.RestoreSessionAsync(transition.Token).ConfigureAwait(false);
            }

            transition.Token.ThrowIfCancellationRequested();
        }

        public async Task SignOutAsync(CancellationToken cancellationToken)
        {
            using var transition = CreateTransitionCancellation(cancellationToken);
            if (_authentication is not null)
            {
                await _authentication.SignOutAsync(transition.Token).ConfigureAwait(false);
            }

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

            if (_authentication is not null)
            {
                _authentication.CurrentUserChanged -= OnCurrentUserChanged;
            }

            CancelAndDispose(accountScope);
            CancelAndDispose(_lifetime);
        }

        private CancellationTokenSource CreateTransitionCancellation(CancellationToken callerToken)
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                return CancellationTokenSource.CreateLinkedTokenSource(callerToken, _lifetime.Token);
            }
        }

        private void OnCurrentUserChanged(object? sender, EventArgs eventArgs)
        {
            CancellationTokenSource previousScope;
            SessionChange change;
            lock (_sync)
            {
                if (_disposed)
                    return;

                var previousAccountId = _currentUser?.Id;
                previousScope = _accountScope;
                _currentUser = _authentication?.CurrentUser;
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

        private void RaiseChanged(SessionChange change)
        {
            var handlers = Changed;
            if (handlers is null)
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
                    Trace.TraceError("A session change observer failed: {0}", exception.GetType().Name);
                }
            }
        }

        private static void CancelAndDispose(CancellationTokenSource source)
        {
            try
            {
                source.Cancel();
            }
            catch (AggregateException exception)
            {
                Trace.TraceError("A session cancellation callback failed: {0}", exception.GetType().Name);
            }
            finally
            {
                source.Dispose();
            }
        }
    }
}
