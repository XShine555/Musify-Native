namespace Native.Core.Services.Session
{
    /// <summary>Store that persists nothing. Used on platforms without a supported secure store and in tests.</summary>
    public sealed class MemorySessionStore : ISecureSessionStore
    {
        private string? _value;

        public ValueTask<string?> LoadAsync(CancellationToken cancellationToken) => ValueTask.FromResult(_value);

        public ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken)
        {
            _value = value;
            return ValueTask.FromResult(true);
        }

        public ValueTask ClearAsync(CancellationToken cancellationToken)
        {
            _value = null;
            return ValueTask.CompletedTask;
        }
    }
}
