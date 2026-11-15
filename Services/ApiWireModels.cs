using System.Text.Json.Serialization;
using Native.Models;

namespace Native.Services
{
    internal sealed record TrackSearchPage(IReadOnlyList<TrackSearchItem> Items, int PageNumber, int PageSize, int PageCount, int TotalItemCount, bool HasPreviousPage, bool HasNextPage);
    internal sealed record TrackSearchItem(Track Track);
    internal sealed record AlbumSearchPage(IReadOnlyList<AlbumSearchItem> Items, int PageNumber, int PageSize, int PageCount, int TotalItemCount, bool HasPreviousPage, bool HasNextPage);
    internal sealed record AlbumSearchItem(Album Album);
    internal sealed record TrackUploadUrls(Guid PictureIntentId, Guid AudioIntentId, string PictureUploadUrl, string AudioUploadUrl);
    internal sealed record TrackUploadUrlsRequest(string PictureFileType, string PictureContentType, string AudioFileType, string AudioContentType, long ExpectedPictureSizeBytes, long ExpectedAudioSizeBytes);
    internal sealed record CreateTrackRequest(string Title, Guid PictureIntentId, Guid AudioIntentId, IReadOnlyList<string> Tags, bool IsExplicit);
    internal sealed record ToggleLikeRequest(Guid TrackId);
    internal sealed record AddPlaylistTrackRequest(Guid TrackId);
    internal sealed record AlbumPlaylistAddResult(int AddedCount);
    internal sealed record ListeningProgressRequest(double PlayedSeconds);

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
    [JsonSerializable(typeof(TrackUpdateRequest))]
    [JsonSerializable(typeof(PlaylistWriteRequest))]
    [JsonSerializable(typeof(PlaylistUpdateRequest))]
    [JsonSerializable(typeof(PictureUploadRequest))]
    [JsonSerializable(typeof(AlbumWriteRequest))]
    [JsonSerializable(typeof(AlbumUpdateRequest))]
    [JsonSerializable(typeof(User))]
    [JsonSerializable(typeof(UserSummary))]
    [JsonSerializable(typeof(UserProfile))]
    [JsonSerializable(typeof(Page<UserSummary>))]
    [JsonSerializable(typeof(bool))]
    internal partial class MusifyJsonContext : JsonSerializerContext
    {
    }
}
