using Microsoft.Extensions.Options;

namespace Musify.Native.Core.Services.Appearance
{
    public sealed class AppearanceOptionsValidator : IValidateOptions<AppearanceOptions>
    {
        public ValidateOptionsResult Validate(string? name, AppearanceOptions options)
        {
            if (options.Theme != AppearanceTheme.Dark && options.Theme != AppearanceTheme.Light)
                return ValidateOptionsResult.Fail("Appearance:Theme must be Dark or Light (MUSIFY_Appearance__Theme).");

            if (options.Layout != AppearanceLayout.Platform && options.Layout != AppearanceLayout.Responsive)
                return ValidateOptionsResult.Fail(
                    "Appearance:Layout must be Platform or Responsive (MUSIFY_Appearance__Layout).");

            return ValidateOptionsResult.Success;
        }
    }
}
