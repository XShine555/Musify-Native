using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.Admin
{
    public enum AdminResourceKind
    {
        Unknown = 0,
        Track,
        [JsonStringEnumMemberName("PlayList")]
        Playlist,
        Album
    }
}
