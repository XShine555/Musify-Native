namespace Native.Services
{
    /// <summary>
    /// Persists the OIDC refresh token across launches using an OS-protected store.
    /// Implementations must never fall back to plaintext storage.
    /// </summary>
    public interface ISecureSessionStore
    {
        /// <summary>Returns the stored value, or null when absent, unreadable, or protection is unavailable.</summary>
        ValueTask<string?> LoadAsync(CancellationToken cancellationToken = default);

        /// <summary>Stores the value. Returns false when no secure storage is available; the caller keeps the session in memory only.</summary>
        ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken = default);

        ValueTask ClearAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>Store that persists nothing. Used on platforms without a supported secure store and in tests.</summary>
    public sealed class MemorySessionStore : ISecureSessionStore
    {
        private string? _value;
        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(_value);
        public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken = default) { _value = value; return ValueTask.FromResult(true); }
        public ValueTask ClearAsync(CancellationToken cancellationToken = default) { _value = null; return ValueTask.CompletedTask; }
    }

    /// <summary>Discards everything; the session lives in memory only.</summary>
    public sealed class NullSessionStore : ISecureSessionStore
    {
        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>(null);
        public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken = default) => ValueTask.FromResult(false);
        public ValueTask ClearAsync(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }
}
