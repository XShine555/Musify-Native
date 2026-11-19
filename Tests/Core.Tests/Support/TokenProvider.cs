using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TokenProvider : IAccessTokenProvider
    {
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>("test-token");
    }
}
