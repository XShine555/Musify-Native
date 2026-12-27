using Musify.Native.Core.Models.Mixes;

namespace Musify.Native.Core.Localization
{
    public static class MixText
    {
        public static string Title(Mix mix) => mix.Kind switch
        {
            MixKind.Discovery => UiText.DiscoveryMixTitle,
            MixKind.Daily => UiText.DailyMixTitle,
            _ => mix.Title
        };

        public static string? Subtitle(Mix mix) => mix.Kind switch
        {
            MixKind.Discovery => UiText.DiscoveryMixSubtitle,
            MixKind.Daily => UiText.DailyMixSubtitle,
            _ => mix.Subtitle
        };
    }
}
