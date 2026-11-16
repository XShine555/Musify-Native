namespace Native.Core.Services;

/// <summary>Store that persists nothing. Used on platforms without a supported secure store and in tests.</summary>
public sealed class MemorySessionStore : ISecureSessionStore
{
    private string? _value;

    public ValueTask<string?> LoadAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(_value);

    public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken = default)
    {
        _value = value;
        return ValueTask.FromResult(true);
    }

    public ValueTask ClearAsync(CancellationToken cancellationToken = default)
    {
        _value = null;
        return ValueTask.CompletedTask;
    }
}
