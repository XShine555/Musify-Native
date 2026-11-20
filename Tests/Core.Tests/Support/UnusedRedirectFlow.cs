using Musify.Native.Core.Services.Authentication;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class UnusedRedirectFlow : IAuthenticationRedirectFlow
    {
        public Task<Uri> WaitForCallbackAsync(
            Uri authorizationUri,
            Uri redirectUri,
            TimeSpan timeout,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("This scenario never starts a browser sign-in.");
    }
}
