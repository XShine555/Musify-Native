using Musify.Native.Core.Authentication;
using Musify.Native.Core.Services.Appearance;

namespace Musify.Native.App
{
    public abstract record StartupResult
    {
        public sealed record Started(
            AppComposition Composition,
            AppearanceTheme Theme,
            IAuthenticationRedirectFlow AuthenticationRedirect) : StartupResult;

        public sealed record Misconfigured(string Reason) : StartupResult;
    }
}
