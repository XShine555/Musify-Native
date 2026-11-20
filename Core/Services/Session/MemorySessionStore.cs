namespace Musify.Native.Core.Services.Session
{
    public sealed class MemorySessionStore : ISecureSessionStore
    {
        string? _value;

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
