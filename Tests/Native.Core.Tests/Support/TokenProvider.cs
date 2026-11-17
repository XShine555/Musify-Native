using Native.Core.Services;

namespace Native.Core.Tests.Support;

public sealed class TokenProvider : IAccessTokenProvider
{
    public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<string?>("test-token");
}
