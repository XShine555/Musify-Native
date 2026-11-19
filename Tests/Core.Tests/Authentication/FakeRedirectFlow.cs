using Musify.Native.Core.Services.Authentication;

namespace Musify.Native.Core.Tests.Authentication
{
    sealed class FakeRedirectFlow(
        Func<Uri, Uri, CancellationToken, Task<Uri>> getCallback)
        : IAuthenticationRedirectFlow
    {
        public Uri? AuthorizationUri { get; private set; }

        public TimeSpan Timeout { get; private set; }

        public Task<Uri> WaitForCallbackAsync(Uri authorizationUri, Uri redirectUri, TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            AuthorizationUri = authorizationUri;
            Timeout = timeout;
            return getCallback(authorizationUri, redirectUri, cancellationToken);
        }
    }
}
