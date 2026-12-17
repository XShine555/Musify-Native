using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(PlaylistPlayBackContext), "Playlist")]
    [JsonDerivedType(typeof(AlbumPlayBackContext), "Album")]
    [JsonDerivedType(typeof(MixPlayBackContext), "Mix")]
    [JsonDerivedType(typeof(FavoritesPlayBackContext), "Favorites")]
    [JsonDerivedType(typeof(LibraryPlayBackContext), "Library")]
    [JsonDerivedType(typeof(TrackPlayBackContext), "Track")]
    [JsonDerivedType(typeof(SelectionPlayBackContext), "Selection")]
    public abstract record PlayBackContext;
}
