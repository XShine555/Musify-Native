using Microsoft.Extensions.Options;

namespace Musify.Native.Core.Api.Http
{
    public sealed class MusifyApiOptionsValidator : IValidateOptions<MusifyApiOptions>
    {
        public ValidateOptionsResult Validate(string? name, MusifyApiOptions options)
        {
            if (options.BaseAddress == null)
                return ValidateOptionsResult.Fail("Api:BaseAddress is not set (MUSIFY_Api__BaseAddress).");

            if (!options.BaseAddress.IsAbsoluteUri
                || (options.BaseAddress.Scheme != Uri.UriSchemeHttp && options.BaseAddress.Scheme != Uri.UriSchemeHttps)
                || !string.IsNullOrEmpty(options.BaseAddress.UserInfo))
            {
                return ValidateOptionsResult.Fail("Api:BaseAddress must be an absolute HTTP(S) URL without user info.");
            }

            return ValidateOptionsResult.Success;
        }
    }
}
