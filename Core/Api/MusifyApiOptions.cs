using Musify.Native.Core.Services.Configuration;

namespace Musify.Native.Core.Api
{
    public sealed record MusifyApiOptions(Uri BaseAddress)
    {
        public static MusifyApiOptions FromEnvironment()
        {
            var configuredAddress = NativeConfiguration.GetValue("MUSIFY_API_BASE_URL", "apiBaseUrl");

            if (!Uri.TryCreate(configuredAddress, UriKind.Absolute, out var baseAddress) ||
                (baseAddress.Scheme != Uri.UriSchemeHttp && baseAddress.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(baseAddress.UserInfo))
            {
                throw new InvalidOperationException(
                    "Set MUSIFY_API_BASE_URL to the configured Musify API HTTP(S) base URL.");
            }

            return new MusifyApiOptions(new Uri(baseAddress.AbsoluteUri.TrimEnd('/') + "/"));
        }
    }
}
