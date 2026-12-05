using Microsoft.Extensions.Options;

namespace Musify.Native.Core.Services.Appearance
{
    public sealed class AppearanceOptionsValidator : IValidateOptions<AppearanceOptions>
    {
        public ValidateOptionsResult Validate(string? name, AppearanceOptions options)
        {
            if (options.Theme != AppearanceTheme.Dark && options.Theme != AppearanceTheme.Light)
                return ValidateOptionsResult.Fail("Appearance:Theme must be Dark or Light (MUSIFY_Appearance__Theme).");

            return ValidateOptionsResult.Success;
        }
    }
}
