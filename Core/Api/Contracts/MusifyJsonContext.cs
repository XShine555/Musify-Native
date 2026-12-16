using System.Text.Json.Serialization;

using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Contracts
{
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        Converters = [
            typeof(JsonStringEnumConverter<TrackAudioStatus>), typeof(JsonStringEnumConverter<PlaylistVisibility>),
            typeof(JsonStringEnumConverter<CoAuthorStatus>), typeof(JsonStringEnumConverter<ResourceRole>),
            typeof(JsonStringEnumConverter<CoAuthorResource>), typeof(JsonStringEnumConverter<NotificationType>),
            typeof(JsonStringEnumConverter<LifeCycleStatus>), typeof(JsonStringEnumConverter<UserRole>),
            typeof(JsonStringEnumConverter<AdminChange>), typeof(JsonStringEnumConverter<AdminResourceKind>)])]
    [JsonSerializable(typeof(Track))]
    [JsonSerializable(typeof(AdminOverview))]
    [JsonSerializable(typeof(StorageUsage))]
    [JsonSerializable(typeof(AdminCollectionTracks))]
    [JsonSerializable(typeof(AdminTrack))]
    [JsonSerializable(typeof(AdminPlaylist))]
    [JsonSerializable(typeof(AdminAlbum))]
    [JsonSerializable(typeof(AdminChangeTrackRequest))]
    [JsonSerializable(typeof(AdminChangePlaylistRequest))]
    [JsonSerializable(typeof(AdminChangeAlbumRequest))]
    [JsonSerializable(typeof(AdminDeletionRequest))]
    [JsonSerializable(typeof(Page<AdminTrack>))]
    [JsonSerializable(typeof(Page<AdminPlaylist>))]
    [JsonSerializable(typeof(Page<AdminAlbum>))]
    [JsonSerializable(typeof(Page<AdminUser>))]
    [JsonSerializable(typeof(Page<AdminActivity>))]
    [JsonSerializable(typeof(Album))]
    [JsonSerializable(typeof(Playlist))]
    [JsonSerializable(typeof(TrackStream))]
    [JsonSerializable(typeof(PlaybackPublicConfig))]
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
    [JsonSerializable(typeof(CoAuthorMembersResponse))]
    [JsonSerializable(typeof(CoAuthorMember))]
    [JsonSerializable(typeof(InviteCoAuthorRequest))]
    [JsonSerializable(typeof(Page<Notification>))]
    [JsonSerializable(typeof(UnreadNotificationCount))]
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
    [JsonSerializable(typeof(ProblemDetails))]
    partial class MusifyJsonContext : JsonSerializerContext
    {
    }
}
