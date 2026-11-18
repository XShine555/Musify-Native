using System.Net;
using System.Text;
using System.Text.Json;
using Native.Core.Models.Albums;
using Native.Core.Models.Shared;
using Native.Core.Models.Mixes;
using Native.Core.Models.PlayBack;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;
using Native.Core.Models.Users;
using Native.Core.Services.Navigation;
using Native.Core.Services.Session;
using Native.Core.PlayBack;
using Native.Core.Api;
using Native.Core.ViewModels;
using Native.Core.Features.Home;
using Native.Core.Features.Profile;
using Native.App;
using Native.Shell.Services;

namespace Native.Tests.Visual;

internal sealed class VisualFixture : IDisposable
{
    private const string LayoutUserId = "layout-sample";

    private readonly HttpClient _httpClient;

    private readonly FixturePlayback _playback;

    private readonly FixtureApiHandler _handler;

    public VisualFixture(VisualState state)
    {
        var isSignedIn = state != VisualState.Anonymous;
        var isFilled = state == VisualState.Filled;
        var authentication = new FixtureAuthentication(isSignedIn
            ? new AuthenticatedUser(LayoutUserId, "ZITADEL Admin")
            : null);
        _playback = new FixturePlayback();
        _handler = new FixtureApiHandler(isFilled);
        _httpClient = new HttpClient(_handler);
        var options = new MusifyApiOptions(new Uri("http://127.0.0.1:1/api/"));
        var api = new MusifyApiClient(_httpClient, options, authentication);
        var navigation = new NavigationService();
        var dispatcher = new AvaloniaUiDispatcher();
        Composition = AppComposition.CreateForTesting(api, _playback, authentication, null, _httpClient, navigation, dispatcher);
        ViewModel = Composition.ViewModel;
    }

    public MusifyViewModel ViewModel { get; }

    public HomeViewModel Home => ViewModel.Home;

    public ProfileViewModel Profile => ViewModel.Profile;

    public AppComposition Composition { get; }

    public int PlaybackDisposeCount => _playback.DisposeCount;

    public int HttpHandlerDisposeCount => _handler.DisposeCount;

    public void PrepareProfile() => _handler.ProfileMode = true;

    public void PrepareSearch() => _handler.SearchMode = true;

    public void FailCatalogRequests(bool fail) => _handler.FailCatalog = fail;

    public void HoldCatalogRequests() => _handler.CatalogGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ReleaseCatalogRequests()
    {
        _handler.CatalogGate?.TrySetResult();
        _handler.CatalogGate = null;
    }

    public void AllowTrackUpdates() => _handler.AllowTrackUpdates = true;

    public void AllowPlaylistWrites() => _handler.AllowPlaylistWrites = true;

    public void AllowAlbumPlaylistWrites() => _handler.AllowAlbumPlaylistWrites = true;

    public IReadOnlyList<(Guid PlaylistId, Guid AlbumId)> AlbumPlaylistWrites => _handler.AlbumPlaylistWrites;

    public void PrepareVisitorProfile() => _handler.VisitorProfileMode = true;

    public void Dispose()
    {
        ReleaseCatalogRequests();
        Composition.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private sealed class FixtureApiHandler(bool isFilled) : HttpMessageHandler
    {
        public int DisposeCount { get; private set; }

        public bool ProfileMode { get; set; }

        public bool SearchMode { get; set; }

        public bool FailCatalog { get; set; }

        public TaskCompletionSource? CatalogGate { get; set; }

        public bool AllowTrackUpdates { get; set; }

        public bool AllowPlaylistWrites { get; set; }

        public bool AllowAlbumPlaylistWrites { get; set; }

        public List<(Guid PlaylistId, Guid AlbumId)> AlbumPlaylistWrites { get; } = [];

        public bool VisitorProfileMode { get; set; }

        private bool _isFollowingVisitor;

        private readonly Dictionary<Guid, Track> _updatedTracks = [];

        private readonly Dictionary<Guid, Playlist> _writtenPlaylists = [];

        private static readonly DateTimeOffset FixtureDate = new(2026, 11, 13, 0, 0, 0, TimeSpan.Zero);

        private static readonly int[] ProfileCounts = [14, 22, 11, 36, 4];

        private static readonly Playlist[] ProfilePlaylists = new[] { "In the Dim Light", "Summer Route", "Sunday Calm", "New Finds", "Favorites" }
            .Select((name, index) => PlaylistOf(601 + index, name, null)).ToArray();

        private static readonly Track[] ProfileTracks = new[] { "Tide", "Breeze", "Vertigo", "On the Other Side" }
            .Select((name, index) => TrackOf(701 + index, name, "Marina Solís", 0)).ToArray();

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private static readonly (string Title, string Artist)[] SearchSongs =
        [
            ("Midnight City", "M83"), ("Midnight Rain", "Taylor Swift"), ("Midnight Sky", "Miley Cyrus"), ("Midnight", "Coldplay"),
            ("Midnight Pretenders", "Tomoko Aran"), ("Midnight Train to Georgia", "Gladys Knight & the Pips"), ("Midnight Rider", "The Allman Brothers Band"), ("Midnight at the Oasis", "Maria Muldaur"),
            ("Midnight Special", "Creedence Clearwater Revival"), ("After Midnight", "Eric Clapton"), ("Midnight Memories", "One Direction"), ("Midnight Blue", "Electric Light Orchestra"),
            ("Midnight Sun", "Zara Larsson"), ("Midnight Love", "girl in red"), ("Midnight Train", "Sam Smith"), ("Midnight Rambler", "The Rolling Stones"),
            ("Midnight Confessions", "The Grass Roots"), ("Midnight Cowboy", "John Barry"), ("Midnight Moonlight", "Jerry Garcia Band"), ("Midnight in Harlem", "Tedeschi Trucks Band"),
            ("Midnight Man", "James Gang"), ("Midnight", "Red Hot Chili Peppers"), ("Midnight Caller", "Badfinger"), ("The Midnight Special", "Lead Belly")
        ];

        private static readonly IReadOnlyList<Track> HomeTracks =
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

        private static readonly IReadOnlyList<Track> LibraryTracks =
        [
            TrackOf(101, "Midnight City", "M83", 243),
            TrackOf(102, "Space Song", "Beach House", 320),
            TrackOf(103, "Aurora", "Alex", 198),
            TrackOf(104, "Something for You", "Alex", 164),
            TrackOf(105, "Ojitos Lindos", "Bad Bunny", 258),
            TrackOf(106, "Horizon", "Alex", 232),
            TrackOf(107, "Golden", "Harry Styles", 208)
        ];

        private static readonly IReadOnlyList<Playlist> HomePlaylists =
        [
            PlaylistOf(201, "Hola", null)
        ];

        private static readonly IReadOnlyList<Mix> HomeMixes =
        [
            MixOf(301, "Daily Frequency", "Your favorites, on one wavelength"),
            MixOf(302, "Gentle Tide", "Slow down and go with the flow"),
            MixOf(303, "Night Drive", "Get lost and find yourself"),
            MixOf(304, "Summer Light", "Energy for every moment"),
            MixOf(305, "Electric Pulse", "Energy to keep going"),
            MixOf(306, "Open Horizon", "A moment to look beyond")
        ];

        private static readonly IReadOnlyList<PopulatedGenre> Genres =
        new[] {
            "Pop", "Rock", "Hip hop", "R&B", "Jazz", "Blues", "Classical", "Electronic", "House", "Techno",
            "Trance", "Dubstep", "Drum and bass", "Metal", "Punk", "Reggae", "Reggaeton", "Country", "Folk",
            "Indie", "K-pop", "Latin", "Soul", "Funk", "Ambient", "Lo-fi"
        }.Select((genre, index) => new PopulatedGenre(genre, 26 - index)).ToArray();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (VisitorProfileMode && request.RequestUri!.AbsolutePath == "/api/users/profile-visitor/follow")
            {
                _isFollowingVisitor = request.Method == HttpMethod.Post;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/likes/toggle")
                return await Json(false);
            if (AllowAlbumPlaylistWrites && request.Method == HttpMethod.Post)
            {
                var segments = request.RequestUri!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (segments.Length == 5 && segments[0] == "api" && segments[1] == "playlists" && segments[3] == "albums" &&
                    Guid.TryParse(segments[2], out var targetPlaylistId) && Guid.TryParse(segments[4], out var targetAlbumId))
                {
                    AlbumPlaylistWrites.Add((targetPlaylistId, targetAlbumId));
                    return await Json(new { addedCount = 3 });
                }
            }
            if (AllowPlaylistWrites && request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/playlists")
            {
                var body = JsonSerializer.Deserialize<PlaylistWriteRequest>(await request.Content!.ReadAsStringAsync(cancellationToken), JsonOptions)!;
                var created = PlaylistOf(5001 + _writtenPlaylists.Count, body.Name, body.Description) with { Visibility = body.Visibility };
                _writtenPlaylists[created.Id] = created;
                return await Json(created);
            }
            if (AllowPlaylistWrites && request.Method == HttpMethod.Put && request.RequestUri!.AbsolutePath.StartsWith("/api/playlists/", StringComparison.Ordinal) && Guid.TryParse(request.RequestUri.Segments.Last(), out var playlistId))
            {
                var body = JsonSerializer.Deserialize<ChangePlaylistRequest>(await request.Content!.ReadAsStringAsync(cancellationToken), JsonOptions)!;
                var original = _writtenPlaylists.GetValueOrDefault(playlistId) ?? HomePlaylists.Single(playlist => playlist.Id == playlistId);
                var updated = original with { Name = body.Name, Description = string.IsNullOrEmpty(body.Description) ? null : body.Description, Visibility = body.Visibility };
                _writtenPlaylists[playlistId] = updated;
                return await Json(updated);
            }
            if (AllowTrackUpdates && request.Method == HttpMethod.Put &&
                request.RequestUri!.AbsolutePath.StartsWith("/api/tracks/", StringComparison.Ordinal) &&
                Guid.TryParse(request.RequestUri.Segments.Last(), out var trackId))
            {
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var original = LibraryTracks.Single(track => track.Id == trackId);
                var updated = original with
                {
                    Title = body.RootElement.GetProperty("title").GetString()!,
                    Tags = body.RootElement.GetProperty("tags").EnumerateArray().Select(item => item.GetString()!).ToArray()
                };
                _updatedTracks[trackId] = updated;
                return await Json(updated);
            }
            if (request.RequestUri!.AbsolutePath is "/api/tracks" or "/api/albums" or "/api/users")
            {
                if (CatalogGate is { } gate)
                    await gate.Task.WaitAsync(cancellationToken);
                if (FailCatalog)
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
            return await CreateResponse(request, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DisposeCount++;
            base.Dispose(disposing);
        }

        private Task<HttpResponseMessage> CreateResponse(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = request.RequestUri!.AbsolutePath;
            if (VisitorProfileMode)
            {
                if (path is "/api/users/profile-visitor" or "/api/users/profile-visitor/profile")
                    return Json(new UserProfile("profile-visitor", "Fixture visitor", null, null, null, FixtureDate.UtcDateTime, _isFollowingVisitor ? 5 : 4, 2, _isFollowingVisitor, true));
                if (path == "/api/tracks/users/profile-visitor")
                    return Json(CreateEmptyPage<Track>(pageSize: 50));
                if (path == "/api/albums/users/profile-visitor")
                    return Json(CreateEmptyPage<Album>(pageSize: 50));
                if (path == "/api/playlists/users/profile-visitor")
                    return Json(CreateEmptyPage<Playlist>(pageSize: 50));
            }
            if (path == "/api/genres")
                return Json(Genres);
            if (path == "/api/genres/available")
                return Json(Genres.Select(genre => new AvailableGenre(genre.Genre, Array.Empty<string>())).ToArray());
            if (isFilled && path == "/api/playlists/users/" + LayoutUserId && request.RequestUri.Query.Contains("pageSize=3"))
                return Json(new Page<Playlist>(new[] { PlaylistOf(202, "Late night drive", null), PlaylistOf(203, "Sunny Days", null), PlaylistOf(204, "At Peace", null) }, 1, 3, 1, 3, false, false));
            if (path.StartsWith("/api/playlists/") && path.EndsWith("/tracks"))
            {
                var profileIndex = Array.FindIndex(ProfilePlaylists, playlist => path.Contains(playlist.Id.ToString()));
                var count = profileIndex >= 0 ? ProfileCounts[profileIndex] : 2;
                if (request.RequestUri.Query.Contains("pageSize=1"))
                    return Json(new Page<Track>(LibraryTracks.Take(1).ToArray(), 1, 1, count, count, false, count > 1));
                return Json(CreatePage(new[] { TrackOf(801, "I Really Want to Stay at Your House", "ZITADEL Admin", 247), TrackOf(802, "Hello", "ZITADEL Admin", 243) }));
            }
            if (path == "/api/users/" + LayoutUserId || path == "/api/users/" + LayoutUserId + "/profile")
                return Json(new UserProfile(LayoutUserId, "Marina Solís", null, null, null, FixtureDate.UtcDateTime, 2418, 318, false, true));
            if (path == "/api/tracks")
            {
                if (!SearchMode)
                    return Json(SearchTrackPage());
                var query = Uri.UnescapeDataString(request.RequestUri.Query.Split('&').FirstOrDefault(part => part.TrimStart('?').StartsWith("name="))?.Split('=', 2)[1] ?? string.Empty);
                var tracks = SearchSongs.Where(song => song.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).Select((song, index) => TrackOf(1001 + index, song.Title, song.Artist, 0)).ToArray();
                return Json(new { items = tracks.Select(track => new { track }).ToArray(), pageNumber = 1, pageSize = 50, pageCount = 1, totalItemCount = tracks.Length, hasPreviousPage = false, hasNextPage = false });
            }
            if (path == "/api/albums")
            {
                if (!SearchMode)
                    return Json(SearchAlbumPage());
                var albums = new[] { "Midnights", "Midnight Memories", "Midnight Marauders" }.Select((title, index) => new Album(GuidFor(1101 + index), title, null, null, "1", 0, null, null, null, FixtureDate.UtcDateTime, FixtureDate.UtcDateTime, Array.Empty<Guid>()));
                return Json(new { items = albums.Select(album => new { album }).ToArray(), pageNumber = 1, pageSize = 50, pageCount = 1, totalItemCount = 3, hasPreviousPage = false, hasNextPage = false });
            }
            if (path == "/api/users")
                return Json(SearchMode ? CreatePage(new[] { new UserSummary(LayoutUserId, "The Midnight", null, null, null, false), new UserSummary("2", "Midnight Kids", null, null, null, false), new UserSummary("3", "Midnight Waves", null, null, null, false) }) : CreateEmptyPage<UserSummary>(24));
            if (path.EndsWith("/stream", StringComparison.Ordinal))
            {
                return Json(new TrackStream(new Uri("http://127.0.0.1:1/media.m3u8"), "visual-ticket", 3600, null, null));
            }
            if (path == "/api/tracks/listens/00000000-0000-0000-0000-000000000000/progress")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            if (!isFilled)
                return EmptyUserResponse(path);
            return FilledUserResponse(path);
        }

        private static Task<HttpResponseMessage> EmptyUserResponse(string path)
        {
            if (path == "/api/likes" || path == "/api/tracks/users/" + LayoutUserId)
                return Json(CreateEmptyPage<Track>(pageSize: 50));
            if (path == "/api/playlists/users/" + LayoutUserId)
                return Json(CreateEmptyPage<Playlist>(pageSize: 50));
            if (path == "/api/albums/users/" + LayoutUserId)
                return Json(CreateEmptyPage<Album>(pageSize: 50));
            if (path == "/api/mixes")
                return Json(Array.Empty<Mix>());
            if (path == "/api/users/" + LayoutUserId + "/listening-history")
                return Json(Array.Empty<Track>());
            if (path == "/api/users/" + LayoutUserId + "/listening-stats")
                return Json(new ListeningStats(0, 0, 0));
            return NotFound(path);
        }

        private Task<HttpResponseMessage> FilledUserResponse(string path)
        {
            string[][] tags = [["Synthpop", "Indie"], ["Dream pop"], ["Indie", "Ambient"], ["Pop"], ["Latin urban", "Pop"], ["Alternative rock"], ["Pop"]];
            string[] statuses = ["Completed", "Completed", "Pending", "Failed", "Completed", "Pending", "Completed"];
            var userTracks = LibraryTracks.Select((track, index) => track with { AudioStatus = statuses[index], Tags = tags[index] })
                .Concat([TrackOf(999, "Raging Wolf", "ZITADEL Admin", 166)])
                .Select(track => _updatedTracks.GetValueOrDefault(track.Id, track)).ToArray();
            if (path == "/api/likes")
                return Json(CreatePage(LibraryTracks));
            if (path == "/api/tracks/users/" + LayoutUserId)
                return Json(CreatePage(ProfileMode ? ProfileTracks : userTracks));
            if (path == "/api/playlists/users/" + LayoutUserId) return Json(CreatePage(ProfileMode ? ProfilePlaylists :
                HomePlaylists.Select(playlist => _writtenPlaylists.GetValueOrDefault(playlist.Id, playlist))
                    .Concat(_writtenPlaylists.Values.Where(playlist => HomePlaylists.All(original => original.Id != playlist.Id))).ToArray()));
            if (path == "/api/albums/users/" + LayoutUserId)
            {
                var albums = ProfileMode ? new[] { "Between Lights", "Horizon", "Near the Sea", "Echoes" }.Select((title, index) => new Album(GuidFor(901 + index), title, "Marina Solís", null, LayoutUserId, 0, null, null, null, FixtureDate.UtcDateTime, FixtureDate.UtcDateTime, Array.Empty<Guid>())).ToArray() : Array.Empty<Album>();
                return Json(CreatePage(albums));
            }
            if (path == "/api/mixes")
                return Json(HomeMixes);
            if (path == "/api/users/" + LayoutUserId + "/listening-history")
                return Json(HomeTracks);
            if (path == "/api/users/" + LayoutUserId + "/listening-stats")
                return Json(new ListeningStats(24, 8 * 3600 + 35 * 60, 7));
            return NotFound(path);
        }

        private static object SearchTrackPage() => new
        {
            items = Array.Empty<object>(),
            pageNumber = 1,
            pageSize = 50,
            pageCount = 1,
            totalItemCount = 0,
            hasPreviousPage = false,
            hasNextPage = false
        };

        private static object SearchAlbumPage() => new
        {
            items = Array.Empty<object>(),
            pageNumber = 1,
            pageSize = 50,
            pageCount = 1,
            totalItemCount = 0,
            hasPreviousPage = false,
            hasNextPage = false
        };

        private static Task<HttpResponseMessage> Json<T>(T value) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(value, JsonOptions), Encoding.UTF8, "application/json")
        });

        private static Task<HttpResponseMessage> NotFound(string path) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("Unmapped visual API path: " + path)
        });

        private static Track TrackOf(int id, string title, string artist, double duration) => new(
            GuidFor(id), title, artist, "Completed", duration, 7, FixtureDate.UtcDateTime, FixtureDate.UtcDateTime,
            "layout-sample", Array.Empty<string>(), false);

        private static Playlist PlaylistOf(int id, string title, string? description) => new(
            GuidFor(id), title, description, null, null, null, id == 201 ? "Private" : "Public", FixtureDate.UtcDateTime,
            FixtureDate.UtcDateTime, Array.Empty<Guid>());

        private static Mix MixOf(int id, string title, string? subtitle) => new(
            GuidFor(id), title, subtitle, 0, Array.Empty<MixItem>());

        private static Guid GuidFor(int id) => new($"00000000-0000-0000-0000-{id:000000000000}");

        private static Page<T> CreateEmptyPage<T>(int pageSize) =>
            new(Array.Empty<T>(), 1, pageSize, 1, 0, false, false);

        private static Page<T> CreatePage<T>(IReadOnlyList<T> items) =>
            new(items, 1, 50, 1, items.Count, false, false);
    }

    private sealed class FixtureAuthentication(AuthenticatedUser? currentUser) : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser => currentUser;

        public bool IsConfigured => true;

        public event EventHandler? CurrentUserChanged { add { } remove { } }

        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken) => ValueTask.FromResult<string?>("visual-fixture-token");

        public Task SignInAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SignOutAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    internal sealed class FixturePlayback : IMediaPlayback
    {
        private double _position;

        private bool _isPlaying;

        public int DisposeCount { get; private set; }

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended { add { } remove { } }

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _position = 0;
            _isPlaying = false;
            Publish(166);
            return Task.CompletedTask;
        }

        public void Pause()
        {
            _isPlaying = false;
            Publish(166);
        }

        public void Resume()
        {
            _isPlaying = true;
            Publish(166);
        }

        public void Stop()
        {
            _isPlaying = false;
            _position = 0;
            Publish(0);
        }

        public void Seek(double positionSeconds)
        {
            _position = Math.Clamp(positionSeconds, 0, 166);
            Publish(166);
        }

        public void SetVolume(double volume) { }

        public void Dispose() => DisposeCount++;

        private void Publish(double duration) => StateChanged?.Invoke(new MediaPlaybackState(_isPlaying, _position, duration, Error: null));
    }
}
