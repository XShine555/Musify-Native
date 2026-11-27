using System.Text.RegularExpressions;

namespace Musify.Native.Core.Localization
{
    public static partial class GenreNames
    {
        public static string DisplayName(string genre) => genre switch
        {
            "HipHop" => "Hip Hop",
            "RnB" => "R&B",
            "DrumAndBass" => "Drum and Bass",
            "KPop" => "K-Pop",
            "Lofi" => "Lo-fi",
            _ => WordBoundary().Replace(genre, "$1 $2")
        };

        [GeneratedRegex("([a-z0-9])([A-Z])")]
        private static partial Regex WordBoundary();
    }
}
