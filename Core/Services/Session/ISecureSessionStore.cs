namespace Musify.Native.Core.Services.Session
{
    public interface ISecureSessionStore
    {
        ValueTask<string?> LoadAsync(CancellationToken cancellationToken);

        ValueTask<bool> SaveAsync(string value, CancellationToken cancellationToken);

        ValueTask ClearAsync(CancellationToken cancellationToken);
    }
}
