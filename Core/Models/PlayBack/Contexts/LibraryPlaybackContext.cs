using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    public sealed record LibraryPlaybackContext(
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackLibrarySort>))]
        PlaybackLibrarySort Sort = PlaybackLibrarySort.Title)
        : PlaybackContext;
}
