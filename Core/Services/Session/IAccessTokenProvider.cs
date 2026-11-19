namespace Musify.Native.Core.Services.Session
{
    public interface IAccessTokenProvider
    {
        ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken);
    }
}
