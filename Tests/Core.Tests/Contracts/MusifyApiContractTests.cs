using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Contracts
{
    public sealed class MusifyApiContractTests
    {
        static BackgroundWork CreateBackground() => new(NullLogger<BackgroundWork>.Instance);

        static readonly Guid _trackId = Guid.Parse("ad2175f7-c6b8-48f0-97ac-a3b78e162176");

        static readonly Guid _playlistId = Guid.Parse("10000000-0000-0000-0000-000000000002");

        const string TrackSearchJson = """
            {"items":[{"track":{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","title":"Test song","artist":"Artist","audioStatus":"Completed","duration":123,"listensCount":1,"createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","ownerUserId":"owner","tags":[],"isExplicit":false}}],"pageNumber":2,"pageSize":50,"pageCount":2,"totalItemCount":51,"hasPreviousPage":true,"hasNextPage":false}
            """;

        static (RecordingHandler Handler, MusifyApiClient Api) CreateAuthenticatedClient()
        {
            var handler = new RecordingHandler { Response = TrackSearchJson };
            var http = new HttpClient(handler);

            return (handler, new MusifyApiClient(http, new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") }, new TokenProvider(), NullLogger<MusifyApiClient>.Instance));
        }

        [Fact(DisplayName = "Search wrapper deserialization")]
        public async Task SearchWrapperDeserializes()
        {
            var (_, api) = CreateAuthenticatedClient();

            var page = await api.Tracks.SearchTracksAsync(
                "a & b",
                pageNumber: 2,
                cancellationToken: TestContext.Current.CancellationToken,
                genre: null,
                pageSize: MusifyApiHttp.DefaultPageSize);

            Assert.True(page.Items.Single().Id == _trackId && page.PageNumber == 2);
        }

        [Fact(DisplayName = "Search URL encoding and base path")]
        public async Task SearchUrlEncodingAndBasePath()
        {
            var (handler, api) = CreateAuthenticatedClient();

            await api.Tracks.SearchTracksAsync(
                "a & b",
                pageNumber: 2,
                cancellationToken: TestContext.Current.CancellationToken,
                genre: null,
                pageSize: MusifyApiHttp.DefaultPageSize);

            Assert.True(
                handler.Address!.AbsolutePath == "/api/tracks"
                    && handler.Address.Query.Contains("name=a%20%26%20b"));
        }

        [Fact(DisplayName = "Optional-auth catalog request carries session")]
        public async Task OptionalAuthCatalogRequestCarriesSession()
        {
            var (handler, api) = CreateAuthenticatedClient();

            await api.Tracks.SearchTracksAsync(
                "a & b",
                pageNumber: 2,
                cancellationToken: TestContext.Current.CancellationToken,
                genre: null,
                pageSize: MusifyApiHttp.DefaultPageSize);

            Assert.Equal("Bearer test-token", handler.Authorization);
        }

        [Fact(DisplayName = "Like JSON contract")]
        public async Task LikeJsonContract()
        {
            var handler = new RecordingHandler { Response = "true" };
            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            await api.Listening.ToggleLikeAsync(_trackId, TestContext.Current.CancellationToken);

            Assert.True(handler.Method == HttpMethod.Post && handler.Body == $"{{\"trackId\":\"{_trackId}\"}}");
        }

        [Fact]
        public async Task AddingAnAlbumPaginatesTracksAndCountsOnlyNewPlaylistEntries()
        {
            var albumId = _trackId;
            var firstTrack = LibrarySeed.Track(1, "Already in playlist", Models.Tracks.TrackAudioStatus.Completed, "Pop");
            var secondTrack = LibrarySeed.Track(2, "New track", Models.Tracks.TrackAudioStatus.Completed, "Pop");

            using var handler = new LibraryServer();
            handler.AlbumTracks[albumId] = [firstTrack, secondTrack];
            handler.PlaylistTracks[_playlistId] = [firstTrack];
            var pageNumbers = new List<int>();
            handler.Intercept = request =>
            {
                if (request.Method != HttpMethod.Get || request.RequestUri?.AbsolutePath != $"/api/albums/{albumId:D}/tracks")
                    return null;

                Assert.Equal("Bearer test-token", request.Headers.Authorization?.ToString());
                var pageNumber = request.RequestUri.Query.Contains("pageNumber=1", StringComparison.Ordinal) ? 1 : 2;
                pageNumbers.Add(pageNumber);

                return TestResponses.Page(
                    new[] { pageNumber == 1 ? firstTrack : secondTrack }, 2, pageNumber, hasNextPage: pageNumber == 1);
            };

            using var http = new HttpClient(handler);
            var api = new MusifyApiClient(
                http, new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);
            var token = TestContext.Current.CancellationToken;
            var addedCount = await api.Playlists.AddAlbumToPlaylistAsync(_playlistId, albumId, token);

            Assert.Equal(1, addedCount);
            Assert.Equal(new[] { 1, 2 }, pageNumbers);
            Assert.Equal(new[] { firstTrack.Id, secondTrack.Id }, handler.PlaylistTracks[_playlistId].Select(track => track.Id));
            Assert.Equal(new[] { HttpMethod.Get, HttpMethod.Get, HttpMethod.Post, HttpMethod.Post },
                handler.Requests.Select(request => request.Method));

            await api.Playlists.AddTrackToPlaylistAsync(_playlistId, secondTrack.Id, token);
            Assert.Equal(2, handler.PlaylistTracks[_playlistId].Count);
        }

        [Fact(DisplayName = "Playlist creation supports the API's optional cover")]
        public async Task PlaylistCreationSupportsOptionalCover()
        {
            var handler = new RecordingHandler
            {
                Response = """{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","name":"Coverless playlist","visibility":"Private","createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","coverTrackIds":[]}"""
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            await api.Playlists.CreatePlaylistAsync(
                new PlaylistWriteRequest("Coverless playlist", null, PlaylistVisibility.Private, null),
                TestContext.Current.CancellationToken);

            using var request = JsonDocument.Parse(handler.Body!);
            Assert.Equal(JsonValueKind.Null, request.RootElement.GetProperty("pictureIntentId").ValueKind);
        }

        [Fact(DisplayName = "Playlist visibility travels as the API enum name")]
        public async Task PlaylistVisibilityTravelsAsTheApiEnumName()
        {
            var handler = new RecordingHandler
            {
                Response = """{"id":"ad2175f7-c6b8-48f0-97ac-a3b78e162176","name":"Shared playlist","visibility":"Public","createdAt":"2026-01-01T00:00:00Z","updatedAt":"2026-01-01T00:00:00Z","coverTrackIds":[]}"""
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            var playlist = await api.Playlists.CreatePlaylistAsync(
                new PlaylistWriteRequest("Shared playlist", null, PlaylistVisibility.Public, null),
                TestContext.Current.CancellationToken);

            using var request = JsonDocument.Parse(handler.Body!);
            Assert.Equal("Public", request.RootElement.GetProperty("visibility").GetString());
            Assert.Equal(PlaylistVisibility.Public, playlist.Visibility);
        }

        [Fact(DisplayName = "Track audio status rejects values the API does not send")]
        public async Task TrackAudioStatusRejectsUnknownValues()
        {
            var handler = new RecordingHandler
            {
                Response = TrackSearchJson.Replace("\"audioStatus\":\"Completed\"", "\"audioStatus\":\"Done\"", StringComparison.Ordinal)
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            await Assert.ThrowsAsync<JsonException>(() => api.Tracks.SearchTracksAsync(
                "a",
                pageNumber: 1,
                cancellationToken: TestContext.Current.CancellationToken,
                genre: null,
                pageSize: MusifyApiHttp.DefaultPageSize));
        }

        [Fact(DisplayName = "Playback stream contract")]
        public async Task PlaybackStreamContract()
        {
            var handler = new RecordingHandler
            {
                Response = """{"manifestUrl":"https://media.test/audio/index.m3u8","ticket":"signed-ticket","expiresInSeconds":60,"listenId":null,"previewDurationSeconds":30}"""
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            var stream = await api.Tracks.GetTrackStreamAsync(_trackId, TestContext.Current.CancellationToken);

            Assert.True(stream.PreviewDurationSeconds == 30 && stream.ManifestUrl.Scheme == "https");
        }

        [Fact(DisplayName = "Anonymous mutation rejected before HTTP")]
        public async Task AnonymousMutationIsRejectedBeforeHttp()
        {
            var handler = new RecordingHandler { Response = "true" };
            var anonymous = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                tokenProvider: null, NullLogger<MusifyApiClient>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => anonymous.Listening.ToggleLikeAsync(_trackId, TestContext.Current.CancellationToken));

            Assert.Equal(0, handler.RequestCount);
        }

        [Fact(DisplayName = "Upstream diagnostics are not exposed")]
        public async Task UpstreamDiagnosticsAreNotExposed()
        {
            var handler = new RecordingHandler
            {
                Status = HttpStatusCode.Forbidden,
                Response = "private upstream diagnostic"
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            var error = await Assert.ThrowsAsync<MusifyApiException>(() => api.Tracks.SearchTracksAsync(
                null,
                cancellationToken: TestContext.Current.CancellationToken,
                genre: null,
                pageNumber: 1,
                pageSize: MusifyApiHttp.DefaultPageSize));

            Assert.DoesNotContain("private upstream diagnostic", error.Message);
        }

        [Fact(DisplayName = "Listening progress excludes seeks and paused time")]
        public async Task ListeningProgressExcludesSeeksAndPausedTime()
        {
            double clockSeconds = 0;
            double reportedSeconds = 0;
            var tracker = new ListenTracker(CreateBackground(), (_, seconds) =>
            {
                reportedSeconds = seconds;
                return Task.CompletedTask;
            }, elapsedSeconds: () => clockSeconds, reportError: null);

            tracker.Begin(_trackId);
            tracker.Observe(new MediaPlaybackState(IsPlaying: true, 0, 300, Error: null));
            clockSeconds = 1;
            tracker.Observe(new MediaPlaybackState(IsPlaying: true, 1, 300, Error: null));
            tracker.Interrupt();
            clockSeconds = 2;
            tracker.Observe(new MediaPlaybackState(IsPlaying: true, 200, 300, Error: null));
            clockSeconds = 3;
            tracker.Observe(new MediaPlaybackState(IsPlaying: false, 201, 300, Error: null));
            clockSeconds = 4;
            tracker.Observe(new MediaPlaybackState(IsPlaying: true, 201, 300, Error: null));
            clockSeconds = 5;
            tracker.Observe(new MediaPlaybackState(IsPlaying: true, 202, 300, Error: null));
            await tracker.FlushAsync();

            Assert.Equal(2d, reportedSeconds);
        }

        [Fact(DisplayName = "Invalid media URL rejected.")]
        public async Task InvalidMediaUrlIsRejected()
        {
            var handler = new RecordingHandler
            {
                Response = """{"manifestUrl":"file:///private/audio","ticket":"signed-ticket","expiresInSeconds":60}"""
            };

            var api = new MusifyApiClient(
                new HttpClient(handler),
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                new TokenProvider(), NullLogger<MusifyApiClient>.Instance);

            await Assert.ThrowsAsync<InvalidDataException>(
                () => api.Tracks.GetTrackStreamAsync(_trackId, TestContext.Current.CancellationToken));
        }
    }
}
