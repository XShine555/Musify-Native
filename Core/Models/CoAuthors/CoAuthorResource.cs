using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.CoAuthors
{
    public enum CoAuthorResource
    {
        Unknown = 0,
        Track = 1,
        [JsonStringEnumMemberName("PlayList")]
        Playlist = 2
    }
}
