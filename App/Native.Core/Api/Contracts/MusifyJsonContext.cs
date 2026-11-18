using System.Text.Json.Serialization;

using Native.Core.Models.Albums;
using Native.Core.Models.Mixes;
using Native.Core.Models.PlayBack;
using Native.Core.Models.Playlists;
using Native.Core.Models.Shared;
using Native.Core.Models.Tracks;
using Native.Core.Models.Uploads;
using Native.Core.Models.Users;

namespace Native.Core.Api.Contracts
{
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(Track))]
    [JsonSerializable(typeof(Album))]
    [JsonSerializable(typeof(Playlist))]
    [JsonSerializable(typeof(TrackStream))]
    [JsonSerializable(typeof(UploadReservation))]
    [JsonSerializable(typeof(Page<Track>))]
    [JsonSerializable(typeof(Page<Album>))]
    [JsonSerializable(typeof(Page<Playlist>))]
    [JsonSerializable(typeof(IReadOnlyList<Track>))]
    [JsonSerializable(typeof(IReadOnlyList<Mix>))]
    [JsonSerializable(typeof(Mix))]
    [JsonSerializable(typeof(ListeningStats))]
    [JsonSerializable(typeof(IReadOnlyList<Album>))]
    [JsonSerializable(typeof(IReadOnlyList<AvailableGenre>))]
    [JsonSerializable(typeof(IReadOnlyList<PopulatedGenre>))]
    [JsonSerializable(typeof(TrackSearchPage))]
    [JsonSerializable(typeof(AlbumSearchPage))]
    [JsonSerializable(typeof(TrackUploadUrls))]
    [JsonSerializable(typeof(TrackUploadUrlsRequest))]
    [JsonSerializable(typeof(CreateTrackRequest))]
    [JsonSerializable(typeof(ToggleLikeRequest))]
    [JsonSerializable(typeof(AddPlaylistTrackRequest))]
    [JsonSerializable(typeof(AlbumPlaylistAddResult))]
    [JsonSerializable(typeof(ListeningProgressRequest))]
    [JsonSerializable(typeof(ChangeTrackRequest))]
    [JsonSerializable(typeof(ChangeTrackImageRequest))]
    [JsonSerializable(typeof(PlaylistWriteRequest))]
    [JsonSerializable(typeof(ChangePlaylistRequest))]
    [JsonSerializable(typeof(ChangePlaylistImageRequest))]
    [JsonSerializable(typeof(PictureUploadRequest))]
    [JsonSerializable(typeof(AlbumWriteRequest))]
    [JsonSerializable(typeof(ChangeAlbumRequest))]
    [JsonSerializable(typeof(ChangeAlbumImageRequest))]
    [JsonSerializable(typeof(User))]
    [JsonSerializable(typeof(UserSummary))]
    [JsonSerializable(typeof(UserProfile))]
    [JsonSerializable(typeof(Page<UserSummary>))]
    [JsonSerializable(typeof(bool))]
    internal partial class MusifyJsonContext : JsonSerializerContext
    {
    }
}
