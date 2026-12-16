namespace Musify.Native.Core.Session
{
    public interface IAccessTokenProvider
    {
        ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken);
    }
}
