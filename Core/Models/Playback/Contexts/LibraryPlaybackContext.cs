using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Playback.Contexts
{
    public sealed record LibraryPlaybackContext(
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlaybackLibrarySort>))]
        PlaybackLibrarySort Sort = PlaybackLibrarySort.Title)
        : PlaybackContext;
}
