using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    public sealed record LibraryPlayBackContext(
        [property: JsonConverter(typeof(JsonStringEnumConverter<PlayBackLibrarySort>))]
        PlayBackLibrarySort Sort = PlayBackLibrarySort.Title)
        : PlayBackContext;
}
