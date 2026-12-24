namespace Musify.Native.Core.Services.Appearance
{
    public sealed class AppearanceOptions
    {
        public const string SectionName = "Appearance";

        public AppearanceTheme Theme { get; set; } = AppearanceTheme.Dark;

        public AppearanceLayout Layout { get; set; } = AppearanceLayout.Platform;
    }
}
