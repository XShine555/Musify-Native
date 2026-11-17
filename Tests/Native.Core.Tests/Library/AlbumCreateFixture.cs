using System.Net;
using Native.Core.Api;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.State;
using Native.Core.Tests.Scenarios;
using Native.Core.Tests.Support;
using static Native.Core.Tests.Support.TestApi;
using static Native.Core.Tests.Support.TestData;

namespace Native.Core.Tests.Library;

public sealed class AlbumCreateFixture : ScenarioFixture
{
    protected override async Task RunAsync()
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
        var retryRejected = false;
        try
        {
            await unknown.Service.CreateWithCoverAsync(unknown.Lease, "Album", null, null,
                new PictureUploadRequest("png", "image/png", 3), retryStream, []);
        }
        catch (InvalidOperationException exception) when (exception.Message.Contains("already created", StringComparison.Ordinal))
        {
            retryRejected = true;
        }

        Check(retryRejected && beforeRetry == unknown.GetCounts() && uploadsBeforeRetry == unknown.Upload.RequestCount,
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

    private static async Task<AlbumCreateCase> RunAlbumCreateAsync(HttpStatusCode status,
        bool failFirstAdd, IReadOnlyList<Track> selectedTracks, bool failAlbumsRefresh = false)
    {
        var upload = new TestUploadServer();
        var authentication = CreateAuthentication();
        var reserveCount = 0;
        var createCount = 0;
        var addTrackCount = 0;
        Album? createdAlbum = null;
        var handler = new DelegatingTestHandler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/albums/upload-picture")
            {
                reserveCount++;
                return Task.FromResult(TestResponses.Json(new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60)));
            }
            if (path == "/api/albums" && request.Method == HttpMethod.Post)
            {
                createCount++;
                if (status != HttpStatusCode.OK) return Task.FromResult(TestResponses.Empty(status));
                createdAlbum = Album(50);
                return Task.FromResult(TestResponses.Json(createdAlbum));
            }
            if (path == "/api/albums/users/owner" && failAlbumsRefresh)
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.ServiceUnavailable));
            if (path.Contains("/tracks/", StringComparison.Ordinal) && path.StartsWith("/api/albums/", StringComparison.Ordinal))
            {
                addTrackCount++;
                return Task.FromResult(failFirstAdd && addTrackCount == 1
                    ? TestResponses.Empty(HttpStatusCode.ServiceUnavailable)
                    : TestResponses.Empty());
            }
            IReadOnlyList<Album> albums = createdAlbum is { } value ? [value] : [];
            return Task.FromResult(LibraryResponses.Read(request, [Track(31), Track(32)], albums));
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
}
