namespace Native.Core.Services;

/// <summary>Discards everything; the session lives in memory only.</summary>
public sealed class NullSessionStore : ISecureSessionStore
{
    public ValueTask<string?> LoadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>(null);

    public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken = default) => ValueTask.FromResult(false);

    public ValueTask ClearAsync(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}
