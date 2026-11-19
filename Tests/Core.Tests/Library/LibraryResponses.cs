using System.Net;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Library
{
    static class LibraryResponses
    {
        public static HttpResponseMessage Read(
            HttpRequestMessage request,
            IReadOnlyList<Track> tracks,
            IReadOnlyList<Album> albums)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/likes")
                return TestResponses.Page<Track>([], totalCount: null, pageNumber: 1, hasNextPage: false);
            if (path == "/api/tracks/users/owner")
                return TestResponses.Page(tracks, totalCount: null, pageNumber: 1, hasNextPage: false);
            if (path == "/api/playlists/users/owner")
                return TestResponses.Page<Playlist>([], totalCount: null, pageNumber: 1, hasNextPage: false);
            if (path == "/api/albums/users/owner")
                return TestResponses.Page(albums, totalCount: null, pageNumber: 1, hasNextPage: false);
            if (path.EndsWith("/tracks", StringComparison.Ordinal))
                return TestResponses.Page<Track>([], totalCount: null, pageNumber: 1, hasNextPage: false);
            if (request.Method == HttpMethod.Put && path.StartsWith("/api/tracks/", StringComparison.Ordinal))
                return TestResponses.Json(
                    tracks.FirstOrDefault() ?? TestData.Track(99, owner: "owner", title: null),
                    statusCode: HttpStatusCode.OK);
            return TestResponses.Empty(HttpStatusCode.NotFound);
        }
    }
}
