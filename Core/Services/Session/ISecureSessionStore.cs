namespace Musify.Native.Core.Services.Session
{
    /// <summary>
    /// Persists the OIDC refresh token across launches using an OS-protected store.
    /// Implementations must never fall back to plaintext storage.
    /// </summary>
    public interface ISecureSessionStore
    {
        /// <summary>Returns the stored value, or null when absent, unreadable, or protection is unavailable.</summary>
        ValueTask<string?> LoadAsync(CancellationToken cancellationToken);

        /// <summary>Stores the value. Returns false when no secure storage is available; the caller keeps the session in memory only.</summary>
        ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken);

        ValueTask ClearAsync(CancellationToken cancellationToken);
    }
}
