using Native.Core.Models.Users;

namespace Native.Core.State.Session
{
    public sealed class SessionLease : IDisposable
    {
        private readonly SessionState _owner;

        private readonly CancellationTokenSource _cancellation;

        private readonly CancellationToken _token;

        private readonly CancellationToken _callerToken;

        private int _disposed;

        internal SessionLease(
            SessionState owner,
            AuthenticatedUser? user,
            long generation,
            CancellationToken callerToken,
            CancellationTokenSource cancellation)
        {
            _owner = owner;
            User = user;
            Generation = generation;
            _callerToken = callerToken;
            _cancellation = cancellation;
            _token = cancellation.Token;
        }

        public AuthenticatedUser? User { get; }

        public string? UserId => User?.Id;

        public long Generation { get; }

        public CancellationToken Token => _token;

        public bool IsCurrent =>
            Volatile.Read(ref _disposed) == 0
            && !_token.IsCancellationRequested
            && !_callerToken.IsCancellationRequested
            && _owner.IsCurrent(this);

        internal SessionState Owner => _owner;

        internal CancellationToken CallerToken => _callerToken;

        internal bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        public void ThrowIfStale()
        {
            if (!IsCurrent)
            {
                throw new OperationCanceledException(
                    "The authentication session changed before the operation completed.",
                    _token);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _cancellation.Dispose();
            }
        }
    }
}
