namespace Musify.Native.Core.Services.Appearance
{
    // The web chooses the light theme with ?theme=light and stays dark otherwise; this setting is its counterpart.
    public sealed class AppearanceOptions
    {
        public const string SectionName = "Appearance";

        public AppearanceTheme Theme { get; set; } = AppearanceTheme.Dark;
    }
}
