using System.Net;
using Native.Core.Models;
using Native.Core.Tests.Support;

namespace Native.Core.Tests.Library;

internal static class LibraryResponses
{
    public static HttpResponseMessage Read(HttpRequestMessage request,
        IReadOnlyList<Track> tracks, IReadOnlyList<Album> albums)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/api/likes") return TestResponses.Page<Track>([]);
        if (path == "/api/tracks/users/owner") return TestResponses.Page(tracks);
        if (path == "/api/playlists/users/owner") return TestResponses.Page<Playlist>([]);
        if (path == "/api/albums/users/owner") return TestResponses.Page(albums);
        if (path.EndsWith("/tracks", StringComparison.Ordinal)) return TestResponses.Page<Track>([]);
        if (request.Method == HttpMethod.Put && path.StartsWith("/api/tracks/", StringComparison.Ordinal))
            return TestResponses.Json(tracks.FirstOrDefault() ?? TestData.Track(99));
        return TestResponses.Empty(HttpStatusCode.NotFound);
    }
}
