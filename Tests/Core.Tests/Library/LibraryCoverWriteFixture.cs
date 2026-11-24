using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using static Musify.Native.Core.Tests.Support.TestApi;
using static Musify.Native.Core.Tests.Support.TestData;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class LibraryCoverWriteFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            await CheckTrackCoverPipelineAsync();
            await CheckPlaylistCoverPipelineAsync();
            await CheckPlaylistWritesWithPartialDetailsAsync();
            await CheckPlaylistClearsDescriptionAndPatchesPictureAsync();
        }

        async Task CheckTrackCoverPipelineAsync()
        {
            await using var upload = new TestUploadServer();
            var authentication = CreateAuthentication(accountId: "owner");
            var reserveCount = 0;
            var updateCount = 0;
            var pictureCount = 0;
            string? pictureBody = null;
            var original = Track(30, owner: "owner", title: null);
            var handler = new DelegatingTestHandler((request, cancellationToken) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/tracks/upload-picture")
                {
                    reserveCount++;
                    return Task.FromResult(
                        TestResponses.Json(
                            new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60),
                            statusCode: HttpStatusCode.OK));
                }

                if (path == $"/api/tracks/{original.Id:D}" && request.Method == HttpMethod.Put)
                {
                    updateCount++;
                    return Task.FromResult(
                        TestResponses.Json(original with { Title = "Updated" }, statusCode: HttpStatusCode.OK));
                }

                if (path == $"/api/tracks/{original.Id:D}/image" && request.Method == HttpMethod.Patch)
                {
                    pictureCount++;
                    return ReadPictureAsync(request, cancellationToken);
                }

                return Task.FromResult(LibraryResponses.Read(request, [original], []));
            });

            async Task<HttpResponseMessage> ReadPictureAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                pictureBody = await request.Content!.ReadAsStringAsync(cancellationToken);

                return TestResponses.Json(original with { Title = "Updated" }, statusCode: HttpStatusCode.OK);
            }

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            var service = new TrackLibraryService(CreateApi(http, authentication), session, store);
            using var lease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            using var content = new MemoryStream([1, 2, 3]);

            var updated = await service.ChangeWithCoverAsync(
                lease,
                original.Id,
                new ChangeTrackRequest("Updated", ["Pop"]),
                new PictureUploadRequest("png", "image/png", 3),
                content);

            Check(updated.Title == "Updated" && reserveCount == 1 && upload.RequestCount == 1
                  && updateCount == 1 && pictureCount == 1
                  && pictureBody != null && pictureBody.Contains("\"imageIntentId\"", StringComparison.Ordinal),
                "Track cover update reserves and uploads one picture, then sends one track update and one image PATCH");
        }

        async Task CheckPlaylistCoverPipelineAsync()
        {
            await using var upload = new TestUploadServer();
            var authentication = CreateAuthentication(accountId: "owner");
            var reserveCount = 0;
            var createCount = 0;
            var playlist = Playlist(21, "Created playlist");
            var handler = new DelegatingTestHandler((request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/playlists/upload-picture")
                {
                    reserveCount++;
                    return Task.FromResult(
                        TestResponses.Json(
                            new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60),
                            statusCode: HttpStatusCode.OK));
                }

                if (path == "/api/playlists" && request.Method == HttpMethod.Post)
                {
                    createCount++;
                    return Task.FromResult(TestResponses.Json(playlist, statusCode: HttpStatusCode.OK));
                }

                return Task.FromResult(LibraryResponses.Read(request, [], []));
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            var service = new PlaylistLibraryService(CreateApi(http, authentication), session, store);
            using var lease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            using var content = new MemoryStream([1, 2, 3]);

            var created = await service.CreateWithCoverAsync(
                lease,
                "Created playlist",
                null,
                PlaylistVisibility.Private,
                new PictureUploadRequest("png", "image/png", 3),
                content);

            Check(created.Playlist.Id == playlist.Id && reserveCount == 1 && upload.RequestCount == 1 && createCount == 1,
                "Playlist cover creation reserves and uploads one picture before one playlist create");
        }

        async Task CheckPlaylistWritesWithPartialDetailsAsync()
        {
            var authentication = CreateAuthentication(accountId: "owner");
            var original = Playlist(22, "Original playlist");
            var created = Playlist(23, "Created playlist");
            var updated = original with { Name = "Updated playlist" };
            var createCount = 0;
            var updateCount = 0;
            Guid? failedPlaylistDetailId = null;
            var handler = new DelegatingTestHandler((request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/playlists" && request.Method == HttpMethod.Post)
                {
                    createCount++;
                    return Task.FromResult(TestResponses.Json(created, statusCode: HttpStatusCode.OK));
                }

                if (path == $"/api/playlists/{original.Id:D}" && request.Method == HttpMethod.Put)
                {
                    updateCount++;
                    return Task.FromResult(TestResponses.Json(updated, statusCode: HttpStatusCode.OK));
                }

                if (path == "/api/playlists/users/owner")
                {
                    IReadOnlyList<Playlist> playlists = updateCount == 0 ? [original, created] : [updated, created];
                    return Task.FromResult(
                        TestResponses.Page(playlists, totalCount: null, pageNumber: 1, hasNextPage: false));
                }

                if (path == $"/api/playlists/{created.Id:D}/tracks" || path == $"/api/playlists/{original.Id:D}/tracks")
                {
                    if (failedPlaylistDetailId != null
                        && path.Contains(failedPlaylistDetailId.Value.ToString("D"), StringComparison.Ordinal)
                        && request.RequestUri.Query.Contains("pageSize=1", StringComparison.Ordinal))
                        return Task.FromResult(TestResponses.Empty(HttpStatusCode.ServiceUnavailable));

                    return Task.FromResult(TestResponses.Page<Track>([], totalCount: 4, pageNumber: 1, hasNextPage: false));
                }

                if (path == "/api/likes")
                    return Task.FromResult(
                        TestResponses.Page<Track>([], totalCount: null, pageNumber: 1, hasNextPage: false));
                if (path == "/api/tracks/users/owner")
                    return Task.FromResult(
                        TestResponses.Page<Track>([], totalCount: null, pageNumber: 1, hasNextPage: false));
                if (path == "/api/albums/users/owner")
                    return Task.FromResult(
                        TestResponses.Page<Album>([], totalCount: null, pageNumber: 1, hasNextPage: false));
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication);
            var api = CreateApi(http, authentication);
            using var store = new LibraryStore(api, session, NullLogger<LibraryStore>.Instance);
            using var loadLease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);
            await store.RefreshAsync(loadLease);

            var navigation = new NavigationService();
            var shell = new LibraryShellDouble();
            using var library = new LibraryViewModel(
                api,
                session,
                store,
                new TrackLibraryService(api, session, store),
                new PlaylistLibraryService(api, session, store),
                new AlbumLibraryService(api, session, store),
                new ImmediateUiDispatcher(),
                navigation,
                new InertLibraryPlayback(),
                shell,
                TimeProvider.System);

            library.Editor.BeginPlaylistCreation();
            library.Editor.Playlist.Name = created.Name;
            failedPlaylistDetailId = created.Id;

            await library.CreatePlaylistAsync(
                new PlaylistWriteRequest(created.Name, null, PlaylistVisibility.Private, null),
                token: TestContext.Current.CancellationToken);

            Check(navigation.CurrentRoute == NativeRoute.Library && library.Editor.Playlist.Name.Length == 0
                  && createCount == 1 && library.HasError
                  && store.Snapshot.Playlists.Select(item => item.Playlist.Id).SequenceEqual([original.Id]),
                "A confirmed playlist create closes and clears its form after detail failures without retrying or inventing a count");

            library.Editor.OpenPlaylistEditor(library.Playlists.Single());
            failedPlaylistDetailId = original.Id;

            await library.ChangePlaylistAsync(
                original.Id,
                new ChangePlaylistRequest(updated.Name, updated.Description, updated.Visibility),
                token: TestContext.Current.CancellationToken);

            Check(updateCount == 1 && library.SelectedCollection?.Playlist?.Name == updated.Name
                  && library.Playlists.Single(item => item.Playlist?.Id == original.Id).Playlist?.Name == updated.Name
                  && store.Snapshot.Playlists.Single(item => item.Playlist.Id == original.Id).TrackCount == null,
                "A confirmed update opens the returned playlist when its summary detail is omitted");
        }

        async Task CheckPlaylistClearsDescriptionAndPatchesPictureAsync()
        {
            await using var upload = new TestUploadServer();
            var authentication = CreateAuthentication(accountId: "owner");
            var original = Playlist(24, "Described playlist") with { Description = "Old text" };
            var intentId = Guid.NewGuid();
            var bodies = new List<(HttpMethod Method, string Path, string Body)>();
            var handler = new DelegatingTestHandler(async (request, token) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (request.Content != null)
                    bodies.Add((request.Method, path, await request.Content.ReadAsStringAsync(token)));

                if (path == "/api/playlists/upload-picture")
                    return TestResponses.Json(
                        new UploadReservation(intentId, upload.UploadUrl, "image/png", 60),
                        statusCode: HttpStatusCode.OK);
                if (path.StartsWith($"/api/playlists/{original.Id:D}", StringComparison.Ordinal) &&
                    (request.Method == HttpMethod.Put || request.Method == HttpMethod.Patch))
                    return TestResponses.Json(original, statusCode: HttpStatusCode.OK);
                return LibraryResponses.Read(request, [], []);
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            var service = new PlaylistLibraryService(CreateApi(http, authentication), session, store);
            using var lease = session.Capture(
                requireSignedIn: true,
                cancellationToken: TestContext.Current.CancellationToken);

            await service.ChangeAsync(
                lease,
                original.Id,
                new ChangePlaylistRequest(original.Name, null, original.Visibility));

            var clear = Assert.Single(bodies, entry => entry.Method == HttpMethod.Put);
            using var clearJson = JsonDocument.Parse(clear.Body);

            Check(clearJson.RootElement.GetProperty("description").ValueKind == JsonValueKind.Null &&
                  clearJson.RootElement.GetProperty("name").GetString() == original.Name &&
                  clearJson.RootElement.GetProperty("visibility").GetString() == original.Visibility.ToString() &&
                  !clearJson.RootElement.TryGetProperty("pictureIntentId", out _),
                "Clearing a playlist description sends a null description with the full metadata");

            bodies.Clear();
            using var content = new MemoryStream([1, 2, 3]);

            await service.ChangeWithCoverAsync(
                lease,
                original.Id,
                new ChangePlaylistRequest(original.Name, "Old text", original.Visibility),
                new PictureUploadRequest("png", "image/png", 3),
                content);

            var requests = bodies
                .Where(entry => entry.Path.StartsWith(
                    "/api/playlists/" + original.Id.ToString("D"),
                    StringComparison.Ordinal))
                .ToArray();
            using var patchJson = requests.Length == 2 ? JsonDocument.Parse(requests[1].Body) : null;

            Check(requests.Length == 2 && requests[0].Method == HttpMethod.Put && requests[1].Method == HttpMethod.Patch &&
                  requests[1].Path.EndsWith("/image", StringComparison.Ordinal) &&
                  !requests[0].Body.Contains("pictureIntentId", StringComparison.Ordinal) &&
                  patchJson!.RootElement.GetProperty("imageIntentId").GetGuid() == intentId,
                "A playlist cover change sends the full PUT and then one image PATCH with the intent");
        }
    }

    sealed class LibraryShellDouble : ILibraryShell
    {
        public bool IsLoading => false;

        public string ErrorMessage { get; private set; } = string.Empty;

        public Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            action(cancellationToken);

        public void SetError(Exception exception) => ErrorMessage = exception.Message;

        public void ClearError() => ErrorMessage = string.Empty;

        public string? ArtistForOwner(string ownerId) => null;
    }
}
