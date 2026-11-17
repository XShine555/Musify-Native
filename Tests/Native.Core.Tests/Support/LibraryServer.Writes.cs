using System.Net;
using System.Text.Json;
using Native.Core.Models;

namespace Native.Core.Tests.Support;

public sealed partial class LibraryServer
{
    private HttpResponseMessage Create(string[] route, string? body)
    {
        switch (route)
        {
            case ["likes", "toggle"]:
                return TestResponses.Json(LikeResult);
            case ["playlists"]:
                var playlistJson = JsonDocument.Parse(body!).RootElement;
                var playlist = new Playlist(Guid.NewGuid(), Text(playlistJson, "name"), Optional(playlistJson, "description"), null, null, null,
                    Text(playlistJson, "visibility"), Now, Now, []);
                OwnedPlaylists.Add(playlist);
                return TestResponses.Json(playlist);
            case ["albums"]:
                var albumJson = JsonDocument.Parse(body!).RootElement;
                var album = new Album(Guid.NewGuid(), Text(albumJson, "title"), Optional(albumJson, "description"),
                    albumJson.TryGetProperty("releaseYear", out var year) && year.ValueKind == JsonValueKind.Number ? year.GetInt32() : null,
                    OwnerId, 0, null, null, null, Now, Now, []);
                OwnedAlbums.Add(album);
                return TestResponses.Json(album);
            case ["tracks"]:
                var trackJson = JsonDocument.Parse(body!).RootElement;
                var track = new Track(Guid.NewGuid(), Text(trackJson, "title"), "Artist", "Completed", 120, 0, Now, Now, OwnerId,
                    [.. StringArray(trackJson, "tags")], trackJson.TryGetProperty("isExplicit", out var explicitFlag) && explicitFlag.GetBoolean());
                OwnedTracks.Add(track);
                return TestResponses.Json(track);
            case ["tracks", "upload-urls"]:
                return TestResponses.JsonText(JsonSerializer.Serialize(new
                {
                    pictureIntentId = Guid.NewGuid(),
                    audioIntentId = Guid.NewGuid(),
                    pictureUploadUrl = StorageUploadUrl,
                    audioUploadUrl = StorageUploadUrl,
                }));
            case ["tracks", "upload-picture"]:
            case ["albums", "upload-picture"]:
            case ["playlists", "upload-picture"]:
                return TestResponses.Json(new UploadReservation(Guid.NewGuid(), StorageUploadUrl, "image/png", 60));
            case ["playlists", var playlistId, "tracks"]:
                var added = TrackById(JsonDocument.Parse(body!).RootElement.GetProperty("trackId").GetGuid());
                if (added is not null) PlaylistTracksFor(Guid.Parse(playlistId)).Add(added);
                return Status(HttpStatusCode.NoContent);
            case ["playlists", _, "albums", _]:
                return TestResponses.JsonText(JsonSerializer.Serialize(new { addedCount = AlbumAddCount }));
            case ["albums", _, "tracks", _]:
            case ["users", _, "follow"]:
                return Status(HttpStatusCode.NoContent);
            default:
                return Status(HttpStatusCode.NotFound);
        }
    }

    private HttpResponseMessage Update(string[] route, string? body)
    {
        switch (route)
        {
            case ["playlists", var playlistId]:
                var playlistIndex = OwnedPlaylists.FindIndex(item => item.Id.ToString("D") == playlistId);
                if (playlistIndex < 0) return Status(HttpStatusCode.NotFound);
                var playlistUpdate = JsonDocument.Parse(body!).RootElement;
                var current = OwnedPlaylists[playlistIndex];
                var updated = current with
                {
                    Name = Optional(playlistUpdate, "newName") ?? current.Name,
                    Description = Optional(playlistUpdate, "newDescription") ?? current.Description,
                    Visibility = Optional(playlistUpdate, "newVisibility") ?? current.Visibility,
                };
                OwnedPlaylists[playlistIndex] = updated;
                return TestResponses.Json(updated);
            case ["tracks", var trackId]:
                var trackIndex = OwnedTracks.FindIndex(item => item.Id.ToString("D") == trackId);
                if (trackIndex < 0) return Status(HttpStatusCode.NotFound);
                var trackUpdate = JsonDocument.Parse(body!).RootElement;
                var currentTrack = OwnedTracks[trackIndex];
                var updatedTrack = currentTrack with
                {
                    Title = Text(trackUpdate, "newTitle"),
                    Tags = [.. StringArray(trackUpdate, "newTags")],
                };
                OwnedTracks[trackIndex] = updatedTrack;
                return TestResponses.Json(updatedTrack);
            case ["albums", var albumId]:
                var albumIndex = OwnedAlbums.FindIndex(item => item.Id.ToString("D") == albumId);
                if (albumIndex < 0) return Status(HttpStatusCode.NotFound);
                var albumUpdate = JsonDocument.Parse(body!).RootElement;
                var currentAlbum = OwnedAlbums[albumIndex];
                var updatedAlbum = currentAlbum with
                {
                    Title = Optional(albumUpdate, "newTitle") ?? currentAlbum.Title,
                    Description = Optional(albumUpdate, "newDescription") ?? currentAlbum.Description,
                };
                OwnedAlbums[albumIndex] = updatedAlbum;
                return TestResponses.Json(updatedAlbum);
            case ["tracks", "listens", var listenId, "progress"]:
                var progress = JsonDocument.Parse(body!).RootElement.GetProperty("playedSeconds").GetDouble();
                ListenProgress.Add((Guid.Parse(listenId), progress));
                return Status(HttpStatusCode.NoContent);
            default:
                return Status(HttpStatusCode.NotFound);
        }
    }

    private HttpResponseMessage Remove(string[] route)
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
                PlaylistTracks.GetValueOrDefault(Guid.Parse(playlistId))?.RemoveAll(item => item.Id.ToString("D") == trackId);
                return Status(HttpStatusCode.NoContent);
            case ["users", _, "follow"]:
                return Status(HttpStatusCode.NoContent);
            default:
                return Status(HttpStatusCode.NotFound);
        }
    }

    private static DateTime Now => DateTime.UnixEpoch;

    private Track? TrackById(Guid id) => FindTrack(id);

    private List<Track> PlaylistTracksFor(Guid playlistId)
    {
        if (!PlaylistTracks.TryGetValue(playlistId, out var tracks)) PlaylistTracks[playlistId] = tracks = [];
        return tracks;
    }

    private static string Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private static string? Optional(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static IEnumerable<string> StringArray(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array) yield break;
        foreach (var item in value.EnumerateArray()) yield return item.GetString()!;
    }
}
