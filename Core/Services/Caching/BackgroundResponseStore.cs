using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.Services.Caching
{
    public sealed class BackgroundResponseStore(FileResponseStore files, BackgroundWork background)
    {
        const long MaximumPendingBytes = 32L * 1024 * 1024;

        readonly Lock _gate = new Lock();

        readonly Dictionary<CacheKey, byte[]> _pending = [];

        long _pendingBytes;

        bool _isWriting;

        public async Task<byte[]?> ReadAsync(CacheKey key, CancellationToken cancellationToken) =>
            FindPending(key) ?? await files.ReadAsync(key, cancellationToken).ConfigureAwait(false);

        public void Write(CacheKey key, byte[] body)
        {
            lock (_gate)
            {
                RemovePending(key);
                if (_pendingBytes + body.Length > MaximumPendingBytes)
                    return;

                _pending[key] = body;
                _pendingBytes += body.Length;
                if (_isWriting)
                    return;

                _isWriting = true;
            }

            background.Run(token => Task.Run(() => WritePendingAsync(token), token), "Write cached responses");
        }

        public void DeleteScope(string scope)
        {
            lock (_gate)
            {
                foreach (var key in _pending.Keys.Where(key => key.Scope == scope).ToArray())
                    RemovePending(key);
            }

            files.DeleteScope(scope);
        }

        async Task WritePendingAsync(CancellationToken cancellationToken)
        {
            var isDrained = false;
            try
            {
                while (TryTakeNext(out var key, out var body))
                {
                    await files.WriteAsync(key, body, cancellationToken).ConfigureAwait(false);
                    if (!TryFinish(key, body))
                        files.Delete(key);
                }

                isDrained = true;
            }
            finally
            {
                if (!isDrained)
                    StopWriting();
            }
        }

        void StopWriting()
        {
            lock (_gate)
                _isWriting = false;
        }

        bool TryTakeNext(out CacheKey key, out byte[] body)
        {
            lock (_gate)
            {
                foreach (var pending in _pending)
                {
                    (key, body) = pending;

                    return true;
                }

                _isWriting = false;
            }

            key = new CacheKey(string.Empty, string.Empty);
            body = [];

            return false;
        }

        bool TryFinish(CacheKey key, byte[] body)
        {
            lock (_gate)
            {
                if (!_pending.TryGetValue(key, out var current))
                    return false;

                if (ReferenceEquals(current, body))
                    RemovePending(key);

                return true;
            }
        }

        byte[]? FindPending(CacheKey key)
        {
            lock (_gate)
                return _pending.GetValueOrDefault(key);
        }

        void RemovePending(CacheKey key)
        {
            if (_pending.Remove(key, out var body))
                _pendingBytes -= body.Length;
        }
    }
}
