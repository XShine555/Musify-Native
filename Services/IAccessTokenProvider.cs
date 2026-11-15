namespace Native.Services
{
    public interface IAccessTokenProvider
    {
        ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);
    }
}
