using System.Text.Json.Serialization;

namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(PlaylistPlaybackContext), "Playlist")]
    [JsonDerivedType(typeof(AlbumPlaybackContext), "Album")]
    [JsonDerivedType(typeof(MixPlaybackContext), "Mix")]
    [JsonDerivedType(typeof(FavoritesPlaybackContext), "Favorites")]
    [JsonDerivedType(typeof(LibraryPlaybackContext), "Library")]
    [JsonDerivedType(typeof(TrackPlaybackContext), "Track")]
    [JsonDerivedType(typeof(SelectionPlaybackContext), "Selection")]
    public abstract record PlaybackContext;
}
