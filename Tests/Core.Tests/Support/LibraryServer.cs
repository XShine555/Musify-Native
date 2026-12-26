using System.Net;
using System.Text.Json;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Tests.Support
{
    public sealed partial class LibraryServer : HttpMessageHandler
    {
        public const string OwnerId = "owner";

        const string EmptyPage = """{"items":[],"pageNumber":1,"pageSize":50,"pageCount":0,"totalItemCount":0,"hasPreviousPage":false,"hasNextPage":false}""";

        public List<ServerRequest> Requests { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage?>? Intercept { get; set; }

        public Dictionary<Guid, Task> StreamGates { get; } = [];
        public Task? TrackSearchGate { get; set; }

        public Func<int, Task<Page<Track>>>? PlaylistPage { get; set; }

        public Dictionary<string, Task> PathGates { get; } = [];

        public Guid? ListenId { get; set; }

        public double? PreviewDurationSeconds { get; set; }

        public bool AllowsAnonymousListening { get; set; } = true;

        public int AnonymousFragmentSeconds { get; set; } = 30;

        public string StorageUploadUrl { get; set; } = "https://storage.test/object";

        public bool LikeResult { get; set; } = true;

        public int PageSize { get; set; } = 50;

        public List<Track> Likes { get; } = [];

        public List<Track> OwnedTracks { get; } = [];

        public List<Playlist> OwnedPlaylists { get; } = [];

        public List<Album> OwnedAlbums { get; } = [];

        public Dictionary<string, List<Track>> UserTracks { get; } = [];

        public Dictionary<string, List<Playlist>> UserPlaylists { get; } = [];

        public Dictionary<string, List<Album>> UserAlbums { get; } = [];

        public Dictionary<string, UserProfile> Profiles { get; } = [];

        public Dictionary<Guid, List<Track>> PlaylistTracks { get; } = [];

        public Dictionary<Guid, List<Track>> AlbumTracks { get; } = [];

        public List<Track> SearchTracks { get; } = [];

        public List<Album> SearchAlbums { get; } = [];

        public List<UserSummary> SearchUsers { get; } = [];

        public List<PopulatedGenre> Genres { get; } = [];

        public List<AvailableGenre> AvailableGenres { get; } = [];

        public List<(Guid ListenId, double PlayedSeconds)> ListenProgress { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new ServerRequest(request.Method, path, body));

            if (PathGates.TryGetValue(path, out var pathGate))
                await pathGate.WaitAsync(cancellationToken);

            var intercepted = Intercept?.Invoke(request);
            if (intercepted != null)
                return intercepted;

            if (PlaylistPage != null
                && path.StartsWith("/api/playlists/", StringComparison.Ordinal)
                && path.EndsWith("/tracks", StringComparison.Ordinal))
            {
                var page = await PlaylistPage(ReadPageNumber(request.RequestUri.Query));

                return TestResponses.Json(page, statusCode: HttpStatusCode.OK);
            }

            if (path == "/api/tracks" && TrackSearchGate != null)
                await TrackSearchGate.WaitAsync(cancellationToken);

            var segments = path.Trim('/').Split('/');
            if (segments.Length == 4 && segments[0] == "api" && segments[1] == "tracks" && segments[3] == "stream")
                return await StreamAsync(Guid.Parse(segments[2]), cancellationToken);
            if (request.Method == HttpMethod.Get)
                return Read(request, segments.Skip(1).ToArray());
            if (request.Method == HttpMethod.Post)
                return Create(segments.Skip(1).ToArray(), body);
            if (request.Method == HttpMethod.Put)
                return Update(segments.Skip(1).ToArray(), body);
            if (request.Method == HttpMethod.Patch)
                return ChangeImage(segments.Skip(1).ToArray());
            if (request.Method == HttpMethod.Delete)
                return Remove(segments.Skip(1).ToArray());
            return Status(HttpStatusCode.MethodNotAllowed);
        }

        public IReadOnlyList<Track> TracksFor(string userId) =>
            userId == OwnerId ? OwnedTracks : UserTracks.GetValueOrDefault(userId) ?? [];

        public IReadOnlyList<Playlist> PlaylistsFor(string userId) =>
            userId == OwnerId ? OwnedPlaylists : UserPlaylists.GetValueOrDefault(userId) ?? [];

        public IReadOnlyList<Album> AlbumsFor(string userId) =>
            userId == OwnerId ? OwnedAlbums : UserAlbums.GetValueOrDefault(userId) ?? [];

        public IReadOnlyList<PlayBackTrack> ResolvePlayBackTracks(PlayBackContext context)
        {
            IEnumerable<Track?> tracks = context switch
            {
                TrackPlayBackContext track => [FindTrack(track.Id)],
                SelectionPlayBackContext selection => selection.TrackIds.Select(FindTrack),
                PlaylistPlayBackContext playlist => PlaylistTracks.GetValueOrDefault(playlist.Id) ?? [],
                AlbumPlayBackContext album => AlbumTracks.GetValueOrDefault(album.Id) ?? [],
                FavoritesPlayBackContext => Likes,
                _ => []
            };

            return tracks
                .OfType<Track>()
                .Select(track => new PlayBackTrack(
                    track.Id,
                    track.Title,
                    track.Artist ?? string.Empty,
                    track.OwnerUserId,
                    track.Duration))
                .ToArray();
        }

        async Task<HttpResponseMessage> StreamAsync(Guid trackId, CancellationToken cancellationToken)
        {
            if (StreamGates.TryGetValue(trackId, out var gate))
                await gate.WaitAsync(cancellationToken);

            return TestResponses.Json(
                new TrackStream(
                    new Uri("https://media.test/manifest.m3u8"),
                    "ticket-" + trackId.ToString("N"),
                    60,
                    ListenId,
                    PreviewDurationSeconds.HasValue ? (int)PreviewDurationSeconds.Value : null),
                statusCode: HttpStatusCode.OK);
        }

        HttpResponseMessage Read(HttpRequestMessage request, string[] route)
        {
            var query = request.RequestUri!.Query;
            switch (route)
            {
                case ["config", "playback"]:
                    return TestResponses.Json(
                        new PlayBackPublicConfig(AllowsAnonymousListening, AnonymousFragmentSeconds),
                        statusCode: HttpStatusCode.OK);
                case ["likes"]:
                    return TestResponses.Page<Track>(Likes, totalCount: null, pageNumber: 1, hasNextPage: false);
                case ["tracks", "users", var user]:
                    return ReadOwnedTracks(user, query);
                case ["albums", "users", var user]:
                    return TestResponses.Page(AlbumsFor(user), totalCount: null, pageNumber: 1, hasNextPage: false);
                case ["playlists", "users", var user]:
                    return TestResponses.Page(PlaylistsFor(user), totalCount: null, pageNumber: 1, hasNextPage: false);
                case ["playlists", var playlist, "tracks"]:
                    return TestResponses.Page(
                        PlaylistTracks.GetValueOrDefault(Guid.Parse(playlist)) ?? [],
                        totalCount: null,
                        pageNumber: 1,
                        hasNextPage: false);
                case ["albums", var album, "tracks"]:
                    return TestResponses.Page(
                        AlbumTracks.GetValueOrDefault(Guid.Parse(album)) ?? [],
                        totalCount: null,
                        pageNumber: 1,
                        hasNextPage: false);
                case ["tracks", _, "co-authors"]:
                case ["playlists", _, "co-authors"]:
                    return TestResponses.Json(new { items = Array.Empty<object>() }, statusCode: HttpStatusCode.OK);
                case ["tracks", var id]:
                    var foundTrack = FindTrack(Guid.Parse(id));
                    return foundTrack != null
                        ? TestResponses.Json(foundTrack, statusCode: HttpStatusCode.OK)
                        : Status(HttpStatusCode.NotFound);
                case ["tracks"]:
                    return SearchPage(
                        SearchTracks.Select(track => (object)new { track }).ToArray(),
                        SearchTracks.Count,
                        query);
                case ["albums"]:
                    return SearchPage(
                        SearchAlbums.Select(album => (object)new { album }).ToArray(),
                        SearchAlbums.Count,
                        query);
                case ["users"]:
                    return SearchPage(SearchUsers.ToArray(), SearchUsers.Count, query);
                case ["genres"]:
                    return TestResponses.Json(Genres, statusCode: HttpStatusCode.OK);
                case ["genres", "available"]:
                    return TestResponses.Json(AvailableGenres, statusCode: HttpStatusCode.OK);
                case ["mixes"]:
                    return TestResponses.JsonText("[]", statusCode: HttpStatusCode.OK);
                case ["users", _, "listening-history"]:
                    return TestResponses.JsonText("[]", statusCode: HttpStatusCode.OK);
                case ["users", _, "listening-stats"]:
                    return TestResponses.JsonText(
                        "{\"tracksThisWeek\":0,\"secondsThisWeek\":0,\"streakDays\":0}",
                        statusCode: HttpStatusCode.OK);
                case ["users", var user, "profile"]:
                    return Profiles.TryGetValue(user, out var profile)
                        ? TestResponses.Json(profile, statusCode: HttpStatusCode.OK)
                        : Status(HttpStatusCode.NotFound);
                case ["users", _, "is-following"]:
                    return TestResponses.Json(false, statusCode: HttpStatusCode.OK);
                case ["playlists", var playlist]:
                    var foundPlaylist = OwnedPlaylists.FirstOrDefault(item => item.Id.ToString("D") == playlist);
                    return foundPlaylist != null
                        ? TestResponses.Json(foundPlaylist, statusCode: HttpStatusCode.OK)
                        : Status(HttpStatusCode.NotFound);
                default:
                    return TestResponses.JsonText(EmptyPage, statusCode: HttpStatusCode.OK);
            }
        }

        HttpResponseMessage ReadOwnedTracks(string user, string query)
        {
            var parameters = System.Web.HttpUtility.ParseQueryString(query);
            var search = parameters["search"];
            var genre = parameters["genre"];
            var status = parameters["audioStatus"];
            var matches = TracksFor(user).Where(track =>
                track.OwnerUserId == user
                && (search == null || $"{track.Title} {track.Artist}".Contains(search, StringComparison.OrdinalIgnoreCase))
                && (genre == null || track.Tags.Contains(genre))
                && (status == null || track.AudioStatus.ToString() == status)).ToArray();
            var pageNumber = ReadPageNumber(query);
            var pageSize = int.TryParse(parameters["pageSize"], out var size) ? size : 50;
            var skip = (pageNumber - 1) * pageSize;
            var items = matches.Skip(skip).Take(pageSize).ToArray();

            return TestResponses.Page(items, matches.Length, pageNumber, skip + items.Length < matches.Length);
        }

        HttpResponseMessage SearchPage(IReadOnlyList<object> items, int totalCount, string query)
        {
            var pageNumber = ReadPageNumber(query);
            var skip = (pageNumber - 1) * PageSize;
            var page = items.Skip(skip).Take(PageSize).ToArray();
            var hasNext = skip + page.Length < totalCount;

            return TestResponses.JsonText(JsonSerializer.Serialize(new
            {
                items = page,
                pageNumber,
                pageSize = PageSize,
                pageCount = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize)),
                totalItemCount = totalCount,
                hasPreviousPage = pageNumber > 1,
                hasNextPage = hasNext,
            }, new JsonSerializerOptions(JsonSerializerDefaults.Web)), statusCode: HttpStatusCode.OK);
        }

        static int ReadPageNumber(string query)
        {
            foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                if (parts[0] == "pageNumber"
                    && parts.Length == 2
                    && int.TryParse(parts[1], out var pageNumber)
                    && pageNumber > 0)
                    return pageNumber;
            }

            return 1;
        }

        Track? FindTrack(Guid id) =>
            OwnedTracks
                .Concat(Likes)
                .Concat(SearchTracks)
                .Concat(UserTracks.Values.SelectMany(tracks => tracks))
                .Concat(PlaylistTracks.Values.SelectMany(tracks => tracks))
                .Concat(AlbumTracks.Values.SelectMany(tracks => tracks))
                .FirstOrDefault(track => track.Id == id);

        static HttpResponseMessage Status(HttpStatusCode statusCode) => new HttpResponseMessage(statusCode);
    }
}
