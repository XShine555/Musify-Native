using System.Net;
using Native.Core.Features.Library;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.State;
using Native.Core.ViewModels;
using static Native.Tests.LibraryStoreChecksSupport;

namespace Native.Tests;

internal static class LibraryWriteChecks
{
    public static async Task RunAsync()
    {
        await CheckTrackCoverPipelineAsync();
        await CheckPlaylistCoverPipelineAsync();
        await CheckPlaylistWritesWithPartialDetailsAsync();
        await CheckAlbumCreateOutcomesAsync();
        await CheckAccountChangesStopCoverWritesAsync();
    }

    private static async Task CheckTrackCoverPipelineAsync()
    {
        await using var upload = new TestUploadServer();
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var updateCount = 0;
        var original = Track(30);
        var handler = new TestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/tracks/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (path == $"/api/tracks/{original.Id:D}" && request.Method == HttpMethod.Put)
            {
                updateCount++;
                return Task.FromResult(Json(original with { Title = "Updated" }));
            }
            return Task.FromResult(ReadResponse(request, [original], []));
        });

        using var http = new HttpClient(handler);
        using var session = new SessionState(authentication);
        using var store = new LibraryStore(CreateApi(http, authentication), session);
        var service = new TrackLibraryService(CreateApi(http, authentication), session, store);
        using var lease = session.Capture(requireSignedIn: true);
        using var content = new MemoryStream([1, 2, 3]);
        var updated = await service.UpdateWithCoverAsync(lease, original.Id, "Updated", ["Pop"],
            new PictureUploadRequest("png", "image/png", 3), content);

        Check(updated.Title == "Updated" && reserveCount == 1 && upload.RequestCount == 1 && updateCount == 1,
            "Track cover update reserves and uploads one picture before one track update");
    }

    private static async Task CheckPlaylistCoverPipelineAsync()
    {
        await using var upload = new TestUploadServer();
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var createCount = 0;
        var playlist = Playlist(21, "Created playlist");
        var handler = new TestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/playlists/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (path == "/api/playlists" && request.Method == HttpMethod.Post)
            {
                createCount++;
                return Task.FromResult(Json(playlist));
            }
            return Task.FromResult(ReadResponse(request, [], []));
        });

        using var http = new HttpClient(handler);
        using var session = new SessionState(authentication);
        using var store = new LibraryStore(CreateApi(http, authentication), session);
        var service = new PlaylistLibraryService(CreateApi(http, authentication), session, store);
        using var lease = session.Capture(requireSignedIn: true);
        using var content = new MemoryStream([1, 2, 3]);
        var created = await service.CreateWithCoverAsync(lease, "Created playlist", null, "Private",
            new PictureUploadRequest("png", "image/png", 3), content);
        Check(created.Playlist.Id == playlist.Id && reserveCount == 1 && upload.RequestCount == 1 && createCount == 1,
            "Playlist cover creation reserves and uploads one picture before one playlist create");
    }

    private static async Task CheckPlaylistWritesWithPartialDetailsAsync()
    {
        var authentication = CreateAuthentication();
        var original = Playlist(22, "Original playlist");
        var created = Playlist(23, "Created playlist");
        var updated = original with { Name = "Updated playlist" };
        var createCount = 0;
        var updateCount = 0;
        Guid? failedPlaylistDetailId = null;
        var handler = new TestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/playlists" && request.Method == HttpMethod.Post)
            {
                createCount++;
                return Task.FromResult(Json(created));
            }
            if (path == $"/api/playlists/{original.Id:D}" && request.Method == HttpMethod.Put)
            {
                updateCount++;
                return Task.FromResult(Json(updated));
            }
            if (path == "/api/playlists/users/owner")
            {
                IReadOnlyList<Playlist> playlists = updateCount == 0 ? [original, created] : [updated, created];
                return Task.FromResult(Page(playlists));
            }
            if (path == $"/api/playlists/{created.Id:D}/tracks" || path == $"/api/playlists/{original.Id:D}/tracks")
            {
                if (failedPlaylistDetailId is { } failedId && path.Contains(failedId.ToString("D"), StringComparison.Ordinal) &&
                    request.RequestUri.Query.Contains("pageSize=1", StringComparison.Ordinal))
                    return Task.FromResult(Empty(HttpStatusCode.ServiceUnavailable));
                return Task.FromResult(Page<Track>([], totalCount: 4));
            }
            if (path == "/api/likes") return Task.FromResult(Page<Track>([]));
            if (path == "/api/tracks/users/owner") return Task.FromResult(Page<Track>([]));
            if (path == "/api/albums/users/owner") return Task.FromResult(Page<Album>([]));
            return Task.FromResult(Empty(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        using var session = new SessionState(authentication);
        var api = CreateApi(http, authentication);
        using var store = new LibraryStore(api, session);
        using var loadLease = session.Capture(requireSignedIn: true);
        await store.RefreshAsync(loadLease);

        var navigation = new NavigationService();
        string errorMessage = string.Empty;
        async Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken token) => await action(token);
        using var library = new LibraryViewModel(api, session, store,
            new TrackLibraryService(api, session, store), new PlaylistLibraryService(api, session, store),
            new AlbumLibraryService(api, session, store), new ImmediateUiDispatcher(), navigation,
            RunLoadingAsync, exception => errorMessage = exception.Message, () => errorMessage = string.Empty,
            () => errorMessage, _ => Task.CompletedTask, _ => Task.CompletedTask, _ => null,
            () => Task.CompletedTask, () => false);

        library.Editor.BeginPlaylistCreation();
        library.Editor.Playlist.Name = created.Name;
        failedPlaylistDetailId = created.Id;
        await library.CreatePlaylistAsync(new PlaylistWriteRequest(created.Name, null, "Private", null));
        Check(navigation.CurrentRoute == NativeRoute.Library && library.Editor.Playlist.Name.Length == 0 &&
              createCount == 1 && library.HasError && store.Snapshot.Playlists.Select(item => item.Playlist.Id).SequenceEqual([original.Id]),
            "A confirmed playlist create closes and clears its form after detail failures without retrying or inventing a count");

        library.Editor.OpenPlaylistEditor(library.Playlists.Single());
        failedPlaylistDetailId = original.Id;
        await library.UpdatePlaylistAsync(original.Id,
            new PlaylistUpdateRequest(updated.Name, updated.Description, null, updated.Visibility));
        Check(updateCount == 1 && library.SelectedCollection?.Playlist?.Name == updated.Name &&
              library.Playlists.Single(item => item.Playlist?.Id == original.Id).Playlist?.Name == updated.Name &&
              store.Snapshot.Playlists.Single(item => item.Playlist.Id == original.Id).TrackCount is null,
            "A confirmed update opens the returned playlist when its summary detail is omitted");
    }

    private static async Task CheckAlbumCreateOutcomesAsync()
    {
        var knownFailure = await RunAlbumCreateAsync(HttpStatusCode.BadRequest, failFirstAdd: false, [Track(31), Track(32)]);
        var knownCounts = knownFailure.GetCounts();
        Check(knownFailure.IsKnownFailure && !knownFailure.Service.IsCreationBlocked &&
              knownCounts.Reserve == 1 && knownCounts.Create == 1 && knownFailure.Upload.RequestCount == 1,
            "A definite album create 4xx unblocks the form after one picture upload");
        await knownFailure.DisposeAsync();

        var unknown = await RunAlbumCreateAsync(HttpStatusCode.InternalServerError, failFirstAdd: false, []);
        Check(unknown.Result is { OutcomeUnknown: true, Album: null } && unknown.Service.IsCreationBlocked,
            "An uncertain album create result remains blocked instead of retrying creation");
        var beforeRetry = unknown.GetCounts();
        var uploadsBeforeRetry = unknown.Upload.RequestCount;
        using var retryStream = new MemoryStream([1, 2, 3]);
        try
        {
            await unknown.Service.CreateWithCoverAsync(unknown.Lease, "Album", null, null,
                new PictureUploadRequest("png", "image/png", 3), retryStream, []);
            throw new InvalidOperationException("A blocked album form unexpectedly retried creation.");
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("already created", StringComparison.Ordinal)) { }
        Check(beforeRetry == unknown.GetCounts() && uploadsBeforeRetry == unknown.Upload.RequestCount,
            "A blocked album form sends no second reservation, upload, or create request");
        await unknown.DisposeAsync();

        var partial = await RunAlbumCreateAsync(HttpStatusCode.OK, failFirstAdd: true,
            [Track(31), Track(32)], failAlbumsRefresh: true);
        var partialCounts = partial.GetCounts();
        Check(partial.Result is { Album: not null, OutcomeUnknown: false, Error: not null, RefreshError: not null } &&
              partialCounts.AddTrack == 1 && partial.Service.IsCreationBlocked,
            "A failed first album track add returns the created album, stops later adds, and preserves refresh failure separately");
        await partial.DisposeAsync();
    }

    private static async Task CheckAccountChangesStopCoverWritesAsync()
    {
        await CheckTrackUpdateStopsAsync();
        await CheckAlbumCreateStopsAsync();
    }

    private static async Task CheckTrackUpdateStopsAsync()
    {
        await using var upload = new TestUploadServer();
        var releaseUpload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        upload.HoldResponse = releaseUpload.Task;
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var updateCount = 0;
        var track = Track(40);
        var handler = new TestHandler((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/tracks/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (request.RequestUri.AbsolutePath == $"/api/tracks/{track.Id:D}" && request.Method == HttpMethod.Put)
                updateCount++;
            return Task.FromResult(ReadResponse(request, [track], []));
        });

        using var http = new HttpClient(handler);
        using var session = new SessionState(authentication);
        using var store = new LibraryStore(CreateApi(http, authentication), session);
        var service = new TrackLibraryService(CreateApi(http, authentication), session, store);
        using var lease = session.Capture(requireSignedIn: true);
        using var content = new MemoryStream([1, 2, 3]);
        var update = service.UpdateWithCoverAsync(lease, track.Id, "Updated", ["Pop"],
            new PictureUploadRequest("png", "image/png", 3), content);
        await upload.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
        releaseUpload.SetResult();
        try { await update; }
        catch (OperationCanceledException) { }
        Check(reserveCount == 1 && updateCount == 0,
            "An account change during cover upload prevents the follow-up track update");
    }

    private static async Task CheckAlbumCreateStopsAsync()
    {
        await using var upload = new TestUploadServer();
        var releaseUpload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        upload.HoldResponse = releaseUpload.Task;
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var createCount = 0;
        var owned = Track(41);
        var handler = new TestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/albums/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (path == "/api/albums" && request.Method == HttpMethod.Post) createCount++;
            return Task.FromResult(ReadResponse(request, [owned], []));
        });

        using var http = new HttpClient(handler);
        using var session = new SessionState(authentication);
        using var store = new LibraryStore(CreateApi(http, authentication), session);
        using (var loadLease = session.Capture(requireSignedIn: true)) await store.RefreshAsync(loadLease);
        var service = new AlbumLibraryService(CreateApi(http, authentication), session, store);
        using var lease = session.Capture(requireSignedIn: true);
        using var content = new MemoryStream([1, 2, 3]);
        var create = service.CreateWithCoverAsync(lease, "Album", null, null,
            new PictureUploadRequest("png", "image/png", 3), content, [owned.Id]);
        await upload.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
        releaseUpload.SetResult();
        try { await create; }
        catch (OperationCanceledException) { }
        Check(reserveCount == 1 && createCount == 0,
            "An account change during cover upload prevents the follow-up album create");
    }

    private static async Task<AlbumCreateCase> RunAlbumCreateAsync(HttpStatusCode status,
        bool failFirstAdd, IReadOnlyList<Track> selectedTracks, bool failAlbumsRefresh = false)
    {
        var upload = new TestUploadServer();
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var createCount = 0;
        var addTrackCount = 0;
        Album? createdAlbum = null;
        var handler = new TestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/albums/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (path == "/api/albums" && request.Method == HttpMethod.Post)
            {
                createCount++;
                if (status != HttpStatusCode.OK) return Task.FromResult(Empty(status));
                createdAlbum = Album(50);
                return Task.FromResult(Json(createdAlbum));
            }
            if (path == "/api/albums/users/owner" && failAlbumsRefresh)
                return Task.FromResult(Empty(HttpStatusCode.ServiceUnavailable));
            if (path.Contains("/tracks/", StringComparison.Ordinal) && path.StartsWith("/api/albums/", StringComparison.Ordinal))
            {
                addTrackCount++;
                return Task.FromResult(failFirstAdd && addTrackCount == 1
                    ? Empty(HttpStatusCode.ServiceUnavailable)
                    : Empty());
            }
            IReadOnlyList<Album> albums = createdAlbum is { } value ? [value] : [];
            return Task.FromResult(ReadResponse(request, [Track(31), Track(32)], albums));
        });

        var http = new HttpClient(handler);
        var session = new SessionState(authentication);
        var store = new LibraryStore(CreateApi(http, authentication), session);
        using (var loadLease = session.Capture(requireSignedIn: true)) await store.RefreshAsync(loadLease);
        var service = new AlbumLibraryService(CreateApi(http, authentication), session, store);
        var lease = session.Capture(requireSignedIn: true);
        var content = new MemoryStream([1, 2, 3]);
        AlbumCreateResult? result = null;
        var isKnownFailure = false;
        try
        {
            result = await service.CreateWithCoverAsync(lease, "Album", null, null,
                new PictureUploadRequest("png", "image/png", 3), content, selectedTracks.Select(track => track.Id).ToArray());
        }
        catch (MusifyApiException exception) when (exception.StatusCode == status && status == HttpStatusCode.BadRequest)
        {
            isKnownFailure = true;
        }

        return new AlbumCreateCase(upload, http, session, store, service, lease, content,
            result, isKnownFailure, () => (reserveCount, createCount, addTrackCount));
    }

    private static HttpResponseMessage ReadResponse(HttpRequestMessage request,
        IReadOnlyList<Track> tracks, IReadOnlyList<Album> albums)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/api/likes") return Page<Track>([]);
        if (path == "/api/tracks/users/owner") return Page(tracks);
        if (path == "/api/playlists/users/owner") return Page<Playlist>([]);
        if (path == "/api/albums/users/owner") return Page(albums);
        if (path.EndsWith("/tracks", StringComparison.Ordinal)) return Page<Track>([]);
        if (request.Method == HttpMethod.Put && path.StartsWith("/api/tracks/", StringComparison.Ordinal))
            return Json(tracks.FirstOrDefault() ?? Track(99));
        return Empty(HttpStatusCode.NotFound);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }
}
