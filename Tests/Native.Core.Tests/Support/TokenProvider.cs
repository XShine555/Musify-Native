using Native.Core.Services.Session;

namespace Native.Core.Tests.Support
{
    public sealed class TokenProvider : IAccessTokenProvider
    {
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>("test-token");
    }
}
