using Microsoft.Extensions.Options;

namespace Musify.Native.Core.Services.Authentication
{
    public sealed class NativeAuthOptionsValidator : IValidateOptions<NativeAuthOptions>
    {
        public ValidateOptionsResult Validate(string? name, NativeAuthOptions options)
        {
            var failures = new List<string>();

            if (options.Issuer == null || options.ClientId == null || options.RedirectUri == null)
            {
                return ValidateOptionsResult.Fail(
                    "Auth:Issuer, Auth:ClientId and Auth:RedirectUri must all be set to enable sign-in.");
            }

            if (string.IsNullOrWhiteSpace(options.ClientId))
                failures.Add("Auth:ClientId must not be empty.");

            if (string.IsNullOrWhiteSpace(options.Scope))
                failures.Add("Auth:Scope must not be empty.");

            if (!IsValidIssuer(options.Issuer, options.AllowInsecureHttp))
            {
                failures.Add("Auth:Issuer must be an absolute HTTPS URL (HTTP is allowed on loopback, or with "
                    + "Auth:AllowInsecureHttp) without user info.");
            }

            if (!IsValidRedirect(options.RedirectUri))
            {
                failures.Add("Auth:RedirectUri must be an absolute HTTPS URL, an HTTP loopback URL or a custom "
                    + "scheme URI, without user info.");
            }

            if (failures.Count > 0)
                return ValidateOptionsResult.Fail(failures);

            return ValidateOptionsResult.Success;
        }

        static bool IsValidIssuer(Uri issuer, bool allowInsecureHttp)
        {
            if (!issuer.IsAbsoluteUri || !string.IsNullOrEmpty(issuer.UserInfo))
                return false;

            return issuer.Scheme == Uri.UriSchemeHttps
                || IsLoopbackHttp(issuer)
                || (allowInsecureHttp && issuer.Scheme == Uri.UriSchemeHttp);
        }

        static bool IsValidRedirect(Uri redirectUri)
        {
            if (!redirectUri.IsAbsoluteUri || !string.IsNullOrEmpty(redirectUri.UserInfo))
                return false;

            return redirectUri.Scheme == Uri.UriSchemeHttps
                || IsLoopbackHttp(redirectUri)
                || (redirectUri.Scheme != Uri.UriSchemeHttp && redirectUri.Scheme != Uri.UriSchemeHttps);
        }

        static bool IsLoopbackHttp(Uri uri) => uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
    }
}
