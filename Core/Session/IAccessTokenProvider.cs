namespace Musify.Native.Core.Session
{
    public interface IAccessTokenProvider
    {
        bool IsOfflineSession => false;

        ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken);
    }
}
