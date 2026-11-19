namespace Musify.Native.Core.Services.Session
{
    /// <summary>Discards everything; the session lives in memory only.</summary>
    public sealed class NullSessionStore : ISecureSessionStore
    {
        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken) => ValueTask.FromResult<string?>(null);

        public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken) => ValueTask.FromResult(false);

        public ValueTask ClearAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
