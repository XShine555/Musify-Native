using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class RemoteQueueState : IDisposable
    {
        readonly Lock _gate = new Lock();

        CancellationTokenSource _epochCancellation = new CancellationTokenSource();

        PlayBackSnapshot? _snapshot;

        long _epoch;

        bool _isDisposed;

        public PlayBackSnapshot? Snapshot
        {
            get
            {
                lock (_gate)
                    return _snapshot;
            }
        }

        public long Epoch
        {
            get
            {
                lock (_gate)
                    return _epoch;
            }
        }

        public RemoteQueueRequest BeginRequest(CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);

                return new RemoteQueueRequest(
                    _epoch,
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _epochCancellation.Token));
            }
        }

        public bool IsCurrent(long epoch)
        {
            lock (_gate)
                return !_isDisposed && _epoch == epoch;
        }

        public PlayBackSnapshot? GetSnapshot(long epoch)
        {
            lock (_gate)
                return _epoch == epoch ? _snapshot : null;
        }

        public bool TryAdvance(PlayBackSnapshot snapshot, long epoch)
        {
            lock (_gate)
            {
                var isOutdated = _snapshot != null && snapshot.Version <= _snapshot.Version;
                if (_isDisposed || epoch != _epoch || isOutdated)
                    return false;

                _snapshot = snapshot;

                return true;
            }
        }

        public void StartNewEpoch()
        {
            CancellationTokenSource previous;
            lock (_gate)
            {
                if (_isDisposed)
                    return;

                previous = _epochCancellation;
                _epochCancellation = new CancellationTokenSource();
                _epoch++;
                _snapshot = null;
            }

            previous.Cancel();
            previous.Dispose();
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_isDisposed)
                    return;

                _isDisposed = true;
            }

            _epochCancellation.Cancel();
            _epochCancellation.Dispose();
        }
    }
}
