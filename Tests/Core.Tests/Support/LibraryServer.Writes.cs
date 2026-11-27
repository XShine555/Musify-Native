using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Tests.Support
{
    public sealed partial class LibraryServer
    {
        HttpResponseMessage Create(string[] route, string? body)
        {
            switch (route)
            {
                case ["likes", "toggle"]:
                    return TestResponses.Json(LikeResult, statusCode: HttpStatusCode.OK);
                case ["playlists"]:
                    var playlistJson = JsonElement.Parse(body!);
                    var playlist = new Playlist(
                        Guid.NewGuid(),
                        Text(playlistJson, "name"),
                        Optional(playlistJson, "description"),
                        null,
                        null,
                        null,
                        ReadVisibility(playlistJson, "visibility"),
                        Now,
                        Now,
                        []);

                    OwnedPlaylists.Add(playlist);
                    return TestResponses.Json(playlist, statusCode: HttpStatusCode.OK);
                case ["albums"]:
                    var albumJson = JsonElement.Parse(body!);
                    var album = new Album(
                        Guid.NewGuid(),
                        Text(albumJson, "title"),
                        Optional(albumJson, "description"),
                        albumJson.TryGetProperty("releaseYear", out var year) && year.ValueKind == JsonValueKind.Number
                            ? year.GetInt32()
                            : null,
                        OwnerId,
                        0,
                        null,
                        null,
                        null,
                        Now,
                        Now,
                        []);

                    OwnedAlbums.Add(album);
                    return TestResponses.Json(album, statusCode: HttpStatusCode.OK);
                case ["tracks"]:
                    var trackJson = JsonElement.Parse(body!);
                    var track = new Track(
                        Guid.NewGuid(),
                        Text(trackJson, "title"),
                        "Artist",
                        TrackAudioStatus.Completed,
                        120,
                        0,
                        Now,
                        Now,
                        OwnerId,
                        [.. StringArray(trackJson, "tags")],
                        trackJson.TryGetProperty("isExplicit", out var explicitFlag) && explicitFlag.GetBoolean());

                    OwnedTracks.Add(track);
                    return TestResponses.Json(track, statusCode: HttpStatusCode.OK);
                case ["tracks", "upload-urls"]:
                    return TestResponses.JsonText(JsonSerializer.Serialize(new
                    {
                        pictureIntentId = Guid.NewGuid(),
                        audioIntentId = Guid.NewGuid(),
                        pictureUploadUrl = StorageUploadUrl,
                        audioUploadUrl = StorageUploadUrl,
                    }), statusCode: HttpStatusCode.OK);
                case ["tracks", "upload-picture"]:
                case ["albums", "upload-picture"]:
                case ["playlists", "upload-picture"]:
                    return TestResponses.Json(
                        new UploadReservation(Guid.NewGuid(), StorageUploadUrl, "image/png", 60),
                        statusCode: HttpStatusCode.OK);
                case ["playlists", var playlistId, "tracks"]:
                    var added = TrackById(JsonElement.Parse(body!).GetProperty("trackId").GetGuid());
                    if (added == null)
                        return Status(HttpStatusCode.NotFound);

                    var playlistTracks = PlaylistTracksFor(Guid.Parse(playlistId));
                    if (playlistTracks.Any(track => track.Id == added.Id))
                        return Status(HttpStatusCode.Conflict);

                    playlistTracks.Add(added);
                    return TestResponses.Json(added, statusCode: HttpStatusCode.Created);
                case ["albums", _, "tracks", _]:
                case ["users", _, "follow"]:
                    return Status(HttpStatusCode.NoContent);
                default:
                    return Status(HttpStatusCode.NotFound);
            }
        }

        HttpResponseMessage Update(string[] route, string? body)
        {
            switch (route)
            {
                case ["playlists", var playlistId]:
                    var playlistIndex = OwnedPlaylists.FindIndex(item => item.Id.ToString("D") == playlistId);
                    if (playlistIndex < 0)
                        return Status(HttpStatusCode.NotFound);

                    var playlistUpdate = JsonElement.Parse(body!);
                    var current = OwnedPlaylists[playlistIndex];
                    var playlistDescription = Optional(playlistUpdate, "description");
                    var updated = current with
                    {
                        Name = Text(playlistUpdate, "name"),
                        Description = string.IsNullOrEmpty(playlistDescription) ? null : playlistDescription,
                        Visibility = ReadVisibility(playlistUpdate, "visibility"),
                    };

                    OwnedPlaylists[playlistIndex] = updated;
                    return TestResponses.Json(updated, statusCode: HttpStatusCode.OK);
                case ["tracks", var trackId]:
                    var trackIndex = OwnedTracks.FindIndex(item => item.Id.ToString("D") == trackId);
                    if (trackIndex < 0)
                        return Status(HttpStatusCode.NotFound);

                    var trackUpdate = JsonElement.Parse(body!);
                    var currentTrack = OwnedTracks[trackIndex];
                    var updatedTrack = currentTrack with
                    {
                        Title = Text(trackUpdate, "title"),
                        Tags = [.. StringArray(trackUpdate, "tags")],
                    };

                    OwnedTracks[trackIndex] = updatedTrack;
                    return TestResponses.Json(updatedTrack, statusCode: HttpStatusCode.OK);
                case ["albums", var albumId]:
                    var albumIndex = OwnedAlbums.FindIndex(item => item.Id.ToString("D") == albumId);
                    if (albumIndex < 0)
                        return Status(HttpStatusCode.NotFound);

                    var albumUpdate = JsonElement.Parse(body!);
                    var currentAlbum = OwnedAlbums[albumIndex];
                    var albumDescription = Optional(albumUpdate, "description");
                    var updatedAlbum = currentAlbum with
                    {
                        Title = Text(albumUpdate, "title"),
                        Description = string.IsNullOrEmpty(albumDescription) ? null : albumDescription,
                        ReleaseYear = albumUpdate.TryGetProperty("releaseYear", out var releaseYear)
                            && releaseYear.ValueKind == JsonValueKind.Number
                            ? releaseYear.GetInt32()
                            : null,
                    };

                    OwnedAlbums[albumIndex] = updatedAlbum;
                    return TestResponses.Json(updatedAlbum, statusCode: HttpStatusCode.OK);
                case ["tracks", "listens", var listenId, "progress"]:
                    var progress = JsonElement.Parse(body!).GetProperty("playedSeconds").GetDouble();
                    ListenProgress.Add((Guid.Parse(listenId), progress));
                    return Status(HttpStatusCode.NoContent);
                default:
                    return Status(HttpStatusCode.NotFound);
            }
        }

        HttpResponseMessage ChangeImage(string[] route, string? body)
        {
            var imageKey = $"pictures/{JsonElement.Parse(body!).GetProperty("imageIntentId").GetGuid():N}";

            switch (route)
            {
                case ["playlists", var playlistId, "image"]:
                    var playlistIndex = OwnedPlaylists.FindIndex(item => item.Id.ToString("D") == playlistId);
                    if (playlistIndex < 0)
                        return Status(HttpStatusCode.NotFound);

                    OwnedPlaylists[playlistIndex] = OwnedPlaylists[playlistIndex] with { MediumImageKeyName = imageKey };
                    return TestResponses.Json(OwnedPlaylists[playlistIndex], statusCode: HttpStatusCode.OK);
                case ["albums", var albumId, "image"]:
                    var albumIndex = OwnedAlbums.FindIndex(item => item.Id.ToString("D") == albumId);
                    if (albumIndex < 0)
                        return Status(HttpStatusCode.NotFound);

                    OwnedAlbums[albumIndex] = OwnedAlbums[albumIndex] with { MediumImageKeyName = imageKey };
                    return TestResponses.Json(OwnedAlbums[albumIndex], statusCode: HttpStatusCode.OK);
                case ["tracks", var trackId, "image"]:
                    var track = OwnedTracks.Find(item => item.Id.ToString("D") == trackId);
                    return track == null
                        ? Status(HttpStatusCode.NotFound)
                        : TestResponses.Json(track, statusCode: HttpStatusCode.OK);
                default:
                    return Status(HttpStatusCode.NotFound);
            }
        }

        HttpResponseMessage Remove(string[] route)
        {
            switch (route)
            {
                case ["playlists", var playlistId]:
                    OwnedPlaylists.RemoveAll(item => item.Id.ToString("D") == playlistId);
                    return Status(HttpStatusCode.NoContent);
                case ["tracks", var trackId]:
                    OwnedTracks.RemoveAll(item => item.Id.ToString("D") == trackId);
                    return Status(HttpStatusCode.NoContent);
                case ["albums", var albumId]:
                    OwnedAlbums.RemoveAll(item => item.Id.ToString("D") == albumId);
                    return Status(HttpStatusCode.NoContent);
                case ["playlists", var playlistId, "tracks", var trackId]:
                    PlaylistTracks.GetValueOrDefault(Guid.Parse(playlistId))?
                        .RemoveAll(item => item.Id.ToString("D") == trackId);
                    return Status(HttpStatusCode.NoContent);
                case ["users", _, "follow"]:
                    return Status(HttpStatusCode.NoContent);
                default:
                    return Status(HttpStatusCode.NotFound);
            }
        }

        static DateTime Now => DateTime.UnixEpoch;

        Track? TrackById(Guid id) => FindTrack(id);

        List<Track> PlaylistTracksFor(Guid playlistId)
        {
            if (!PlaylistTracks.TryGetValue(playlistId, out var tracks))
                PlaylistTracks[playlistId] = tracks = [];

            return tracks;
        }

        static PlaylistVisibility ReadVisibility(JsonElement element, string property) =>
            Enum.Parse<PlaylistVisibility>(Text(element, property), ignoreCase: false);

        static string Text(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()!
                : string.Empty;

        static string? Optional(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        static IEnumerable<string> StringArray(JsonElement element, string property)
        {
            if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
                yield break;

            foreach (var item in value.EnumerateArray())
                yield return item.GetString()!;
        }
    }
}
