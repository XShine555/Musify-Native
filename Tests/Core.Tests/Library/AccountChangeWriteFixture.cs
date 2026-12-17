using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.Support.TestApi;
using static Musify.Native.Core.Tests.Support.TestData;
using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Tests.Library
{
    public sealed class AccountChangeWriteFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            await CheckTrackUpdateStopsAsync();
            await CheckAlbumCreateStopsAsync();
        }

        async Task CheckTrackUpdateStopsAsync()
        {
            await using var upload = new TestUploadServer();
            var releaseUpload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            upload.HoldResponse = releaseUpload.Task;
            var authentication = CreateAuthentication(accountId: "owner");
            var reserveCount = 0;
            var updateCount = 0;
            var track = Track(40, owner: "owner", title: null);
            var handler = new DelegatingTestHandler((request, _) =>
            {
                if (request.RequestUri!.AbsolutePath == "/api/tracks/upload-picture")
                {
                    reserveCount++;
                    return Task.FromResult(
                        TestResponses.Json(
                            new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60),
                            statusCode: HttpStatusCode.OK));
                }

                if (request.RequestUri.AbsolutePath == $"/api/tracks/{track.Id:D}" && request.Method == HttpMethod.Put)
                    updateCount++;

                return Task.FromResult(LibraryResponses.Read(request, [track], []));
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            var service = new TrackLibraryService(CreateApi(http, authentication), session, store);
            using var lease = session.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            using var content = new MemoryStream([1, 2, 3]);

            var update = service.ChangeWithCoverAsync(
                lease,
                track.Id,
                new ChangeTrackRequest("Updated", ["Pop"]),
                new PictureUploadRequest("png", "image/png", 3),
                content);
            await upload.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
            releaseUpload.SetResult();

            try
            {
                await update;
            }
            catch (OperationCanceledException)
            {
            }

            Check(reserveCount == 1 && updateCount == 0,
                "An account change during cover upload prevents the follow-up track update");
        }

        async Task CheckAlbumCreateStopsAsync()
        {
            await using var upload = new TestUploadServer();
            var releaseUpload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            upload.HoldResponse = releaseUpload.Task;
            var authentication = CreateAuthentication(accountId: "owner");
            var reserveCount = 0;
            var createCount = 0;
            var owned = Track(41, owner: "owner", title: null);
            var handler = new DelegatingTestHandler((request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/api/albums/upload-picture")
                {
                    reserveCount++;
                    return Task.FromResult(
                        TestResponses.Json(
                            new UploadReservation(Guid.NewGuid(), upload.UploadUrl, "image/png", 60),
                            statusCode: HttpStatusCode.OK));
                }

                if (path == "/api/albums" && request.Method == HttpMethod.Post)
                    createCount++;

                return Task.FromResult(LibraryResponses.Read(request, [owned], []));
            });

            using var http = new HttpClient(handler);
            using var session = new SessionState(authentication, NullLogger<SessionState>.Instance);
            using var store = new LibraryStore(CreateApi(http, authentication), session, NullLogger<LibraryStore>.Instance);
            using (var loadLease = session.Capture(
                       AuthRequirement.Required,
                       cancellationToken: TestContext.Current.CancellationToken))
                await store.RefreshAsync(loadLease);

            var service = new AlbumLibraryService(CreateApi(http, authentication), session, store);
            using var lease = session.Capture(
                AuthRequirement.Required,
                cancellationToken: TestContext.Current.CancellationToken);
            using var content = new MemoryStream([1, 2, 3]);

            var create = service.CreateWithCoverAsync(
                lease,
                "Album",
                null,
                null,
                new PictureUploadRequest("png", "image/png", 3),
                content,
                [owned.Id]);
            await upload.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(new AuthenticatedUser("next-owner", "Next owner"));
            releaseUpload.SetResult();

            try
            {
                await create;
            }
            catch (OperationCanceledException)
            {
            }

            Check(reserveCount == 1 && createCount == 0,
                "An account change during cover upload prevents the follow-up album create");
        }
    }
}
