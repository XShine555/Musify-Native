using Musify.Native.Core.Localization;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    public sealed record AdminCollectionSong(Guid Id, string Title, string Artist, double DurationSeconds)
    {
        public string DurationText => DurationFormatter.TotalMinutesClock(DurationSeconds);

        public string OptionLabel => UiTextFormatter.Format(UiText.CommaSeparatedPairFormat, Title, Artist);

        public string RemoveLabel { get; init; } = string.Empty;
    }
}
