using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.App;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Pages.Home;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Session;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shell.Services;

namespace Musify.Native.VisualTests.Support
{
    sealed partial class VisualFixture : IDisposable
    {
        internal const string LayoutUserId = "layout-sample";

        readonly HttpClient _httpClient;

        readonly FixturePlayBack _playBack;

        readonly FixtureApiHandler _handler;

        public VisualFixture(VisualState state)
            : this(state, new InMemoryRemoteQueue())
        {
        }

        public VisualFixture(VisualState state, IRemoteQueue remoteQueue)
            : this(state, remoteQueue, isAdministrator: false)
        {
        }

        public VisualFixture(VisualState state, bool isAdministrator)
            : this(state, new InMemoryRemoteQueue(), isAdministrator)
        {
        }

        VisualFixture(VisualState state, IRemoteQueue remoteQueue, bool isAdministrator)
        {
            var isSignedIn = state != VisualState.Anonymous;
            var isFilled = state == VisualState.Filled;
            var authentication = new FixtureAuthentication(isSignedIn
                ? new AuthenticatedUser(LayoutUserId, "ZITADEL Admin") { IsAdministrator = isAdministrator }
                : null);
            _playBack = new FixturePlayBack();
            _handler = new FixtureApiHandler(isFilled);
            _httpClient = new HttpClient(_handler);
            var options = new MusifyApiOptions { BaseAddress = new Uri("http://127.0.0.1:1/api/") };
            var api = new MusifyApiClient(
                _httpClient,
                new StorageHttpClient(new HttpClient()),
                options,
                authentication,
                NullLoggerFactory.Instance);
            var app = VisualComposition.Create(api, _playBack, authentication, remoteQueue, _httpClient);
            Composition = app.Composition;
            ViewModel = app.ViewModels;
            if (remoteQueue is InMemoryRemoteQueue queue)
                queue.ResolveTracks = ResolvePlayBackTracks;
        }

        public TestViewModels ViewModel { get; }

        public HomeViewModel Home => ViewModel.Home;

        public ViewedProfileViewModel Profile => ViewModel.Profile;

        public AppComposition Composition { get; }

        public int PlayBackDisposeCount => _playBack.DisposeCount;

        public int HttpHandlerDisposeCount => _handler.DisposeCount;

        public void PrepareProfile() => _handler.ProfileMode = true;

        public void PrepareSearch() => _handler.SearchMode = true;

        public void FailCatalogRequests(bool fail) => _handler.FailCatalog = fail;

        public void HoldCatalogRequests() =>
            _handler.CatalogGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseCatalogRequests()
        {
            _handler.CatalogGate?.TrySetResult();
            _handler.CatalogGate = null;
        }

        public void HoldRequests(string pathPrefix)
        {
            _handler.HeldPathPrefix = pathPrefix;
            _handler.HeldGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void ReleaseHeldRequests()
        {
            _handler.HeldPathPrefix = string.Empty;
            _handler.HeldGate.TrySetResult();
        }

        public void AllowTrackUpdates() => _handler.AllowTrackUpdates = true;

        public List<Track> ExtraOwnedTracks => _handler.ExtraOwnedTracks;

        public Track? LeadingOwnedTrack
        {
            set => _handler.LeadingOwnedTrack = value;
        }

        public void AllowPlaylistWrites() => _handler.AllowPlaylistWrites = true;

        public static Track AlbumFixtureTrack => FixtureApiHandler.AlbumFixtureTrack;

        public void AllowAlbumPlaylistWrites() => _handler.AllowAlbumPlaylistWrites = true;

        public IReadOnlyList<AlbumPlaylistWrite> AlbumPlaylistWrites => _handler.AlbumPlaylistWrites;

        public void PrepareVisitorProfile() => _handler.VisitorProfileMode = true;

        public void Dispose()
        {
            ReleaseCatalogRequests();
            ReleaseHeldRequests();
            Composition.DisposeAsync().CompleteSynchronously();
        }

        IReadOnlyList<PlayBackTrack> ResolvePlayBackTracks(PlayBackContext context)
        {
            var shown = ViewModel.Catalog.MyTracks
                .Concat(ViewModel.Catalog.FavoriteTracks)
                .Concat(ViewModel.Browser.Selected?.Tracks ?? [])
                .Concat(ViewModel.Music.DisplayedTracks)
                .Concat(ViewModel.Search.Tracks)
                .Concat(ViewModel.Home.RecentTracks)
                .Concat(ViewModel.Profile.ProfileTracks)
                .Select(row => row.Track)
                .DistinctBy(track => track.Id)
                .ToDictionary(track => track.Id);

            var trackIds = context switch
            {
                TrackPlayBackContext track => [track.Id],
                SelectionPlayBackContext selection => selection.TrackIds,
                FavoritesPlayBackContext => ViewModel.Catalog.FavoriteTracks.Select(row => row.Id).ToArray(),
                _ => ViewModel.Browser.Selected?.Tracks.Select(row => row.Id).ToArray() ?? []
            };

            return trackIds
                .Select(id => shown[id])
                .Select(track => new PlayBackTrack(
                    track.Id,
                    track.Title,
                    track.Artist ?? string.Empty,
                    track.OwnerUserId,
                    track.Duration))
                .ToArray();
        }

        sealed partial class FixtureApiHandler(bool isFilled) : HttpMessageHandler
        {
            public int DisposeCount { get; private set; }

            public bool ProfileMode { get; set; }

            public bool SearchMode { get; set; }

            public bool FailCatalog { get; set; }

            public TaskCompletionSource? CatalogGate { get; set; }

            public bool AllowTrackUpdates { get; set; }

            public string HeldPathPrefix { get; set; } = string.Empty;

            public TaskCompletionSource HeldGate { get; set; } = new TaskCompletionSource();

            public List<Track> ExtraOwnedTracks { get; } = [];

            public Track? LeadingOwnedTrack { get; set; }

            public bool AllowPlaylistWrites { get; set; }

            public bool AllowAlbumPlaylistWrites { get; set; }

            public List<AlbumPlaylistWrite> AlbumPlaylistWrites { get; } = [];

            public bool VisitorProfileMode { get; set; }

            bool _isFollowingVisitor;

            sealed record SearchSong(string Title, string Artist);

            readonly Dictionary<Guid, Track> _updatedTracks = [];

            readonly Dictionary<Guid, Playlist> _writtenPlaylists = [];

            static readonly DateTimeOffset _fixtureDate = new DateTimeOffset(2026, 11, 13, 0, 0, 0, TimeSpan.Zero);

            static readonly int[] _profileCounts = [14, 22, 11, 36, 4];

            static readonly Playlist[] _profilePlaylists =
                new[] { "In the Dim Light", "Summer Route", "Sunday Calm", "New Finds", "Favorites" }
                    .Select((name, index) => PlaylistOf(601 + index, name, null))
                .ToArray();

            static readonly Track[] _profileTracks = new[] { "Tide", "Breeze", "Vertigo", "On the Other Side" }
                .Select((name, index) => TrackOf(701 + index, name, "Marina Solís", 0))
                .ToArray();

            static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() }
            };

            static readonly SearchSong[] _searchSongs =
            [
                new SearchSong("Midnight City", "M83"),
                new SearchSong("Midnight Rain", "Taylor Swift"),
                new SearchSong("Midnight Sky", "Miley Cyrus"),
                new SearchSong("Midnight", "Coldplay"),
                new SearchSong("Midnight Pretenders", "Tomoko Aran"),
                new SearchSong("Midnight Train to Georgia", "Gladys Knight & the Pips"),
                new SearchSong("Midnight Rider", "The Allman Brothers Band"),
                new SearchSong("Midnight at the Oasis", "Maria Muldaur"),
                new SearchSong("Midnight Special", "Creedence Clearwater Revival"),
                new SearchSong("After Midnight", "Eric Clapton"),
                new SearchSong("Midnight Memories", "One Direction"),
                new SearchSong("Midnight Blue", "Electric Light Orchestra"),
                new SearchSong("Midnight Sun", "Zara Larsson"),
                new SearchSong("Midnight Love", "girl in red"),
                new SearchSong("Midnight Train", "Sam Smith"),
                new SearchSong("Midnight Rambler", "The Rolling Stones"),
                new SearchSong("Midnight Confessions", "The Grass Roots"),
                new SearchSong("Midnight Cowboy", "John Barry"),
                new SearchSong("Midnight Moonlight", "Jerry Garcia Band"),
                new SearchSong("Midnight in Harlem", "Tedeschi Trucks Band"),
                new SearchSong("Midnight Man", "James Gang"),
                new SearchSong("Midnight", "Red Hot Chili Peppers"),
                new SearchSong("Midnight Caller", "Badfinger"),
                new SearchSong("The Midnight Special", "Lead Belly")
            ];

            static readonly IReadOnlyList<Track> _homeTracks =
            [
                TrackOf(1, "Midnight City", "M83", 243),
                TrackOf(2, "Something About Us", "Daft Punk", 232),
                TrackOf(3, "Sunset Lover", "Petit Biscuit", 237),
                TrackOf(4, "Space Song", "Beach House", 320),
                TrackOf(5, "A Walk", "Tycho", 316),
                TrackOf(6, "Blinding Lights", "The Weeknd", 200),
                TrackOf(7, "BIRDS OF A FEATHER", "Billie Eilish", 210),
                TrackOf(8, "Ojitos Lindos", "Bad Bunny", 200),
                TrackOf(9, "Instant Crush", "Daft Punk", 200),
                TrackOf(10, "Golden", "Harry Styles", 200)
            ];

            static readonly IReadOnlyList<Track> _libraryTracks =
            [
                TrackOf(101, "Midnight City", "M83", 243),
                TrackOf(102, "Space Song", "Beach House", 320),
                TrackOf(103, "Aurora", "Alex", 198),
                TrackOf(104, "Something for You", "Alex", 164),
                TrackOf(105, "Ojitos Lindos", "Bad Bunny", 258),
                TrackOf(106, "Horizon", "Alex", 232),
                TrackOf(107, "Golden", "Harry Styles", 208)
            ];

            static readonly IReadOnlyList<Playlist> _homePlaylists =
            [
                PlaylistOf(201, "Hola", null)
            ];

            static readonly IReadOnlyList<Mix> _homeMixes =
            [
                MixOf(301, "Daily Frequency", "Your favorites, on one wavelength"),
                MixOf(302, "Gentle Tide", "Slow down and go with the flow"),
                MixOf(303, "Night Drive", "Get lost and find yourself"),
                MixOf(304, "Summer Light", "Energy for every moment"),
                MixOf(305, "Electric Pulse", "Energy to keep going"),
                MixOf(306, "Open Horizon", "A moment to look beyond")
            ];

            static readonly IReadOnlyList<PopulatedGenre> _genres =
            new[] {
                "Pop", "Rock", "Hip hop", "R&B", "Jazz", "Blues", "Classical", "Electronic", "House", "Techno",
                "Trance", "Dubstep", "Drum and bass", "Metal", "Punk", "Reggae", "Reggaeton", "Country", "Folk",
                "Indie", "K-pop", "Latin", "Soul", "Funk", "Ambient", "Lo-fi"
            }.Select((genre, index) => new PopulatedGenre(genre, 26 - index)).ToArray();

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                if (HeldPathPrefix.Length > 0
                    && request.RequestUri!.AbsolutePath.StartsWith(HeldPathPrefix, StringComparison.Ordinal))
                    await HeldGate.Task.WaitAsync(cancellationToken);

                if (VisitorProfileMode && request.RequestUri!.AbsolutePath == "/api/users/profile-visitor/follow")
                {
                    _isFollowingVisitor = request.Method == HttpMethod.Post;
                    return new HttpResponseMessage(HttpStatusCode.NoContent);
                }

                if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/likes/toggle")
                    return await JsonAsync(value: false);

                var resourcePath = request.RequestUri?.AbsolutePath ?? string.Empty;
                var adminResponse = CreateAdminResponseAsync(request, resourcePath);
                if (adminResponse != null)
                    return await adminResponse;

                if (request.Method == HttpMethod.Get && resourcePath == "/api/config/playback")
                    return await JsonAsync(new { allowAnonymousListening = true, anonymousFragmentSeconds = 30 });

                if (request.Method == HttpMethod.Get && resourcePath == "/api/notifications/unread-count")
                    return await JsonAsync(new { count = 0 });

                if (request.Method == HttpMethod.Get && resourcePath == "/api/notifications")
                    return await JsonAsync(CreatePage(Array.Empty<Musify.Native.Core.Models.Notifications.Notification>()));

                if (request.Method == HttpMethod.Get && resourcePath.EndsWith("/co-authors", StringComparison.Ordinal))
                    return await JsonAsync(new { items = Array.Empty<object>() });

                if (AllowAlbumPlaylistWrites)
                {
                    var segments = resourcePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    if (request.Method == HttpMethod.Get && segments.Length == 4
                        && segments[1] == "albums" && segments[3] == "tracks")
                        return await JsonAsync(CreatePage(new[] { AlbumFixtureTrack }));

                    if (request.Method == HttpMethod.Post && segments.Length == 4
                        && segments[1] == "playlists" && segments[3] == "tracks"
                        && Guid.TryParse(segments[2], out var targetPlaylistId) && request.Content != null)
                    {
                        var body = JsonElement.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
                        var addedTrackId = body.GetProperty("trackId").GetGuid();
                        AlbumPlaylistWrites.Add(new AlbumPlaylistWrite(targetPlaylistId, addedTrackId));
                        var response = await JsonAsync(AlbumFixtureTrack);
                        response.StatusCode = HttpStatusCode.Created;
                        return response;
                    }
                }

                if (AllowPlaylistWrites
                    && request.Method == HttpMethod.Post
                    && request.RequestUri!.AbsolutePath == "/api/playlists")
                {
                    var body = JsonSerializer.Deserialize<PlaylistWriteRequest>(
                        await request.Content!.ReadAsStringAsync(cancellationToken),
                        _jsonOptions)!;
                    var created = PlaylistOf(5001 + _writtenPlaylists.Count, body.Name, body.Description)
                        with
                    { Visibility = body.Visibility };
                    _writtenPlaylists[created.Id] = created;
                    return await JsonAsync(created);
                }

                if (AllowPlaylistWrites
                    && request.Method == HttpMethod.Put
                    && request.RequestUri!.AbsolutePath.StartsWith("/api/playlists/", StringComparison.Ordinal)
                    && Guid.TryParse(request.RequestUri.Segments.Last(), out var playlistId))
                {
                    var body = JsonSerializer.Deserialize<ChangePlaylistRequest>(
                        await request.Content!.ReadAsStringAsync(cancellationToken),
                        _jsonOptions)!;
                    var original = _writtenPlaylists.GetValueOrDefault(playlistId)
                        ?? _homePlaylists.Single(playlist => playlist.Id == playlistId);
                    var updated = original with
                    {
                        Name = body.Name,
                        Description = string.IsNullOrEmpty(body.Description) ? null : body.Description,
                        Visibility = body.Visibility
                    };

                    _writtenPlaylists[playlistId] = updated;

                    return await JsonAsync(updated);
                }

                if (AllowTrackUpdates && request.Method == HttpMethod.Put &&
                    request.RequestUri!.AbsolutePath.StartsWith("/api/tracks/", StringComparison.Ordinal) &&
                    Guid.TryParse(request.RequestUri.Segments.Last(), out var trackId))
                {
                    using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                    var original = _libraryTracks.Single(track => track.Id == trackId);
                    var updated = original with
                    {
                        Title = body.RootElement.GetProperty("title").GetString()!,
                        Tags = body.RootElement.GetProperty("tags")
                            .EnumerateArray()
                            .Select(item => item.GetString()!)
                            .ToArray()
                    };

                    _updatedTracks[trackId] = updated;

                    return await JsonAsync(updated);
                }

                var requestPath = request.RequestUri!.AbsolutePath;
                if (requestPath == "/api/tracks" || requestPath == "/api/albums" || requestPath == "/api/users")
                {
                    var gate = CatalogGate;
                    if (gate != null)
                        await gate.Task.WaitAsync(cancellationToken);

                    if (FailCatalog)
                        return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                }

                return await CreateResponseAsync(request, cancellationToken);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    DisposeCount++;
                base.Dispose(disposing);
            }

            Task<HttpResponseMessage> CreateResponseAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = request.RequestUri!.AbsolutePath;
                if (VisitorProfileMode)
                {
                    if (path == "/api/users/profile-visitor" || path == "/api/users/profile-visitor/profile")
                        return JsonAsync(new UserProfile(
                            "profile-visitor",
                            "Fixture visitor",
                            null,
                            null,
                            null,
                            _fixtureDate.UtcDateTime,
                            _isFollowingVisitor ? 5 : 4,
                            2,
                            IsFollowing: _isFollowingVisitor,
                            CanViewFollowers: true));
                    if (path == "/api/tracks/users/profile-visitor")
                        return JsonAsync(CreateEmptyPage<Track>(pageSize: 50));
                    if (path == "/api/albums/users/profile-visitor")
                        return JsonAsync(CreateEmptyPage<Album>(pageSize: 50));
                    if (path == "/api/playlists/users/profile-visitor")
                        return JsonAsync(CreateEmptyPage<Playlist>(pageSize: 50));
                }

                if (path == "/api/genres")
                    return JsonAsync(_genres);
                if (path == "/api/genres/available")
                    return JsonAsync(_genres.Select(genre => new AvailableGenre(genre.Genre, Array.Empty<string>())).ToArray());
                if (isFilled
                    && path == "/api/playlists/users/" + LayoutUserId
                    && request.RequestUri.Query.Contains("pageSize=3"))
                    return JsonAsync(new Page<Playlist>(
                        new[]
                        {
                            PlaylistOf(202, "Late night drive", null),
                            PlaylistOf(203, "Sunny Days", null),
                            PlaylistOf(204, "At Peace", null)
                        },
                        1,
                        3,
                        1,
                        3,
                        HasPreviousPage: false,
                        HasNextPage: false));
                if (path.StartsWith("/api/playlists/", StringComparison.Ordinal) && path.EndsWith("/tracks", StringComparison.Ordinal))
                {
                    var profileIndex = Array.FindIndex(
                        _profilePlaylists,
                        playlist => path.Contains(playlist.Id.ToString()));
                    var count = profileIndex >= 0 ? _profileCounts[profileIndex] : 2;
                    if (request.RequestUri.Query.Contains("pageSize=1"))
                        return JsonAsync(new Page<Track>(
                            _libraryTracks.Take(1).ToArray(),
                            1,
                            1,
                            count,
                            count,
                            HasPreviousPage: false,
                            HasNextPage: count > 1));
                    return JsonAsync(CreatePage(new[]
                    {
                        TrackOf(801, "I Really Want to Stay at Your House", "ZITADEL Admin", 247),
                        TrackOf(802, "Hello", "ZITADEL Admin", 243)
                    }));
                }

                if (path == "/api/users/" + LayoutUserId || path == "/api/users/" + LayoutUserId + "/profile")
                    return JsonAsync(new UserProfile(
                        LayoutUserId,
                        "Marina Solís",
                        null,
                        null,
                        null,
                        _fixtureDate.UtcDateTime,
                        2418,
                        318,
                        IsFollowing: false,
                        CanViewFollowers: true));
                if (path == "/api/tracks")
                {
                    if (!SearchMode)
                        return JsonAsync(SearchTrackPage());

                    var query = Uri.UnescapeDataString(request.RequestUri.Query
                        .Split('&')
                        .FirstOrDefault(part => part.TrimStart('?').StartsWith("name=", StringComparison.Ordinal))
                        ?.Split('=', 2)[1]
                        ?? string.Empty);
                    var tracks = _searchSongs
                        .Where(song => song.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
                        .Select((song, index) => TrackOf(1001 + index, song.Title, song.Artist, 0))
                        .ToArray();
                    return JsonAsync(new
                    {
                        items = tracks.Select(track => new { track }).ToArray(),
                        pageNumber = 1,
                        pageSize = 50,
                        pageCount = 1,
                        totalItemCount = tracks.Length,
                        hasPreviousPage = false,
                        hasNextPage = false
                    });
                }

                if (path == "/api/albums")
                {
                    if (!SearchMode)
                        return JsonAsync(SearchAlbumPage());

                    var albums = new[] { "Midnights", "Midnight Memories", "Midnight Marauders" }
                        .Select((title, index) => new Album(
                            GuidFor(1101 + index),
                            title,
                            null,
                            null,
                            "1",
                            0,
                            null,
                            null,
                            null,
                            _fixtureDate.UtcDateTime,
                            _fixtureDate.UtcDateTime,
                            Array.Empty<Guid>()));
                    return JsonAsync(new
                    {
                        items = albums.Select(album => new { album }).ToArray(),
                        pageNumber = 1,
                        pageSize = 50,
                        pageCount = 1,
                        totalItemCount = 3,
                        hasPreviousPage = false,
                        hasNextPage = false
                    });
                }

                if (path == "/api/users")
                    return JsonAsync(SearchMode
                        ? CreatePage(new[]
                        {
                            new UserSummary(LayoutUserId, "The Midnight", null, null, null, IsFollowedByViewer:false),
                            new UserSummary("2", "Midnight Kids", null, null, null, IsFollowedByViewer:false),
                            new UserSummary("3", "Midnight Waves", null, null, null, IsFollowedByViewer:false)
                        })
                        : CreateEmptyPage<UserSummary>(24));
                if (path.EndsWith("/stream", StringComparison.Ordinal))
                {
                    return JsonAsync(new TrackStream(
                        new Uri("http://127.0.0.1:1/media.m3u8"),
                        "visual-ticket",
                        3600,
                        null,
                        null));
                }

                if (path == "/api/tracks/listens/00000000-0000-0000-0000-000000000000/progress")
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
                }

                if (!isFilled)
                    return EmptyUserResponseAsync(path);

                return FilledUserResponseAsync(path, request.RequestUri.Query);
            }

            static Task<HttpResponseMessage> EmptyUserResponseAsync(string path)
            {
                if (path == "/api/likes" || path == "/api/tracks/users/" + LayoutUserId)
                    return JsonAsync(CreateEmptyPage<Track>(pageSize: 50));
                if (path == "/api/playlists/users/" + LayoutUserId)
                    return JsonAsync(CreateEmptyPage<Playlist>(pageSize: 50));
                if (path == "/api/albums/users/" + LayoutUserId)
                    return JsonAsync(CreateEmptyPage<Album>(pageSize: 50));
                if (path == "/api/mixes")
                    return JsonAsync(Array.Empty<Mix>());
                if (path == "/api/users/" + LayoutUserId + "/listening-history")
                    return JsonAsync(Array.Empty<Track>());
                if (path == "/api/users/" + LayoutUserId + "/listening-stats")
                    return JsonAsync(new ListeningStats(0, 0, 0));

                return NotFoundAsync(path);
            }

            static Page<Track> CreateOwnedTracksPage(IReadOnlyList<Track> tracks, string query)
            {
                var parameters = System.Web.HttpUtility.ParseQueryString(query);
                var search = parameters["search"];
                var genre = parameters["genre"];
                var status = parameters["audioStatus"];
                var matches = tracks.Where(track =>
                    (search == null || $"{track.Title} {track.Artist}".Contains(search, StringComparison.OrdinalIgnoreCase))
                    && (genre == null || track.Tags.Contains(genre))
                    && (status == null || track.AudioStatus.ToString() == status)).ToArray();
                var pageNumber = int.TryParse(parameters["pageNumber"], out var number) ? number : 1;
                var pageSize = int.TryParse(parameters["pageSize"], out var size) ? size : 50;
                var skip = (pageNumber - 1) * pageSize;
                var page = matches.Skip(skip).Take(pageSize).ToArray();
                var pageCount = (matches.Length + pageSize - 1) / pageSize;

                return new Page<Track>(
                    page, pageNumber, pageSize, pageCount, matches.Length, pageNumber > 1, pageNumber < pageCount);
            }

            Task<HttpResponseMessage> FilledUserResponseAsync(string path, string query)
            {
                string[][] tags =
                [
                    ["Synthpop", "Indie"],
                    ["Dream pop"],
                    ["Indie", "Ambient"],
                    ["Pop"],
                    ["Latin urban", "Pop"],
                    ["Alternative rock"],
                    ["Pop"]
                ];
                TrackAudioStatus[] statuses =
                [
                    TrackAudioStatus.Completed,
                    TrackAudioStatus.Completed,
                    TrackAudioStatus.Pending,
                    TrackAudioStatus.Failed,
                    TrackAudioStatus.Completed,
                    TrackAudioStatus.Pending,
                    TrackAudioStatus.Completed
                ];
                var userTracks = _libraryTracks
                    .Select((track, index) => track with { AudioStatus = statuses[index], Tags = tags[index] })
                    .Concat([TrackOf(999, "Raging Wolf", "ZITADEL Admin", 166)])
                    .Concat(ExtraOwnedTracks)
                    .Prepend(LeadingOwnedTrack)
                    .OfType<Track>()
                    .Select(track => _updatedTracks.GetValueOrDefault(track.Id, track))
                    .ToArray();
                if (path == "/api/likes")
                    return JsonAsync(CreatePage(_libraryTracks));
                if (path == "/api/tracks/users/" + LayoutUserId)
                    return JsonAsync(CreateOwnedTracksPage(ProfileMode ? _profileTracks : userTracks, query));
                if (path == "/api/playlists/users/" + LayoutUserId)
                {
                    return JsonAsync(CreatePage(ProfileMode
                        ? _profilePlaylists
                        : _homePlaylists
                            .Select(playlist => _writtenPlaylists.GetValueOrDefault(playlist.Id, playlist))
                            .Concat(_writtenPlaylists.Values
                                .Where(playlist => _homePlaylists.All(original => original.Id != playlist.Id)))
                            .ToArray()));
                }

                if (path == "/api/albums/users/" + LayoutUserId)
                {
                    var albums = ProfileMode
                        ? new[] { "Between Lights", "Horizon", "Near the Sea", "Echoes" }
                            .Select((title, index) => new Album(
                                GuidFor(901 + index),
                                title,
                                "Marina Solís",
                                null,
                                LayoutUserId,
                                0,
                                null,
                                null,
                                null,
                                _fixtureDate.UtcDateTime,
                                _fixtureDate.UtcDateTime,
                                Array.Empty<Guid>()))
                            .ToArray()
                        : Array.Empty<Album>();
                    return JsonAsync(CreatePage(albums));
                }

                if (path == "/api/mixes")
                    return JsonAsync(_homeMixes);
                if (path == "/api/users/" + LayoutUserId + "/listening-history")
                    return JsonAsync(_homeTracks);
                if (path == "/api/users/" + LayoutUserId + "/listening-stats")
                    return JsonAsync(new ListeningStats(24, 8 * 3600 + 35 * 60, 7));

                return NotFoundAsync(path);
            }

            static object SearchTrackPage() => new
            {
                items = Array.Empty<object>(),
                pageNumber = 1,
                pageSize = 50,
                pageCount = 1,
                totalItemCount = 0,
                hasPreviousPage = false,
                hasNextPage = false
            };

            static object SearchAlbumPage() => new
            {
                items = Array.Empty<object>(),
                pageNumber = 1,
                pageSize = 50,
                pageCount = 1,
                totalItemCount = 0,
                hasPreviousPage = false,
                hasNextPage = false
            };

            static Task<HttpResponseMessage> JsonAsync<T>(T value) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        JsonSerializer.Serialize(value, _jsonOptions),
                        Encoding.UTF8,
                        "application/json")
                });

            static Task<HttpResponseMessage> NotFoundAsync(string path) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("Unmapped visual API path: " + path)
                });

            public static Track AlbumFixtureTrack => TrackOf(810, "Album fixture song", "Musify", 220);

            static Track TrackOf(int id, string title, string artist, double duration) => new Track(
                GuidFor(id),
                title,
                artist,
                TrackAudioStatus.Completed,
                duration,
                7,
                _fixtureDate.UtcDateTime,
                _fixtureDate.UtcDateTime,
                "layout-sample",
                Array.Empty<string>(),
                IsExplicit: false);

            static Playlist PlaylistOf(int id, string title, string? description) => new Playlist(
                GuidFor(id),
                title,
                description,
                null,
                null,
                null,
                id == 201 ? PlaylistVisibility.Private : PlaylistVisibility.Public,
                _fixtureDate.UtcDateTime,
                _fixtureDate.UtcDateTime,
                Array.Empty<Guid>());

            static Mix MixOf(int id, string title, string? subtitle) => new Mix(
                GuidFor(id),
                MixKind.Unknown,
                title,
                subtitle,
                0,
                Array.Empty<MixItem>());

            static Guid GuidFor(int id) => new Guid($"00000000-0000-0000-0000-{id:000000000000}");

            static Page<T> CreateEmptyPage<T>(int pageSize) =>
                new Page<T>(Array.Empty<T>(), 1, pageSize, 1, 0, HasPreviousPage: false, HasNextPage: false);

            static Page<T> CreatePage<T>(IReadOnlyList<T> items) =>
                new Page<T>(items, 1, 50, 1, items.Count, HasPreviousPage: false, HasNextPage: false);
        }

        sealed class FixtureAuthentication(AuthenticatedUser? currentUser) : IAuthenticationSession
        {
            public AuthenticatedUser? CurrentUser => currentUser;

            public bool IsConfigured => true;

            public event EventHandler? CurrentUserChanged
            {
                add
                {
                }

                remove
                {
                }
            }

            public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) =>
                ValueTask.FromResult<string?>("visual-fixture-token");

            public Task SignInAsync(CancellationToken cancellationToken) => Task.CompletedTask;

            public Task SignOutAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        }
    }
}
