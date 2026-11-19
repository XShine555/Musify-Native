using System.Net;
using System.Text;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.Workflows.WorkflowResponses;

namespace Musify.Native.Core.Tests.Workflows
{
    sealed class WorkflowRoutingHandler : HttpMessageHandler
    {
        const string PlaylistJson = "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"My playlist\",\"visibility\":\"Private\",\"createdAt\":\"2026-01-01T00:00:00Z\",\"updatedAt\":\"2026-01-01T00:00:00Z\",\"coverTrackIds\":[]}";

        public Task? StreamDelay { get; set; }

        public Task? LibraryDelay { get; set; }

        public TaskCompletionSource? PlaylistDetailDelay { get; set; }

        public bool RejectNextSearch { get; set; }

        public bool FailAlbumLibrary { get; set; }

        public Task? ListeningHistoryDelay { get; set; }

        public TaskCompletionSource StreamRequested { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource LibraryRequested { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource PlaylistDetailRequested { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ListeningHistoryRequested { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource UploadRequested { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool UploadWasCancelled { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/tracks/upload-urls")
            {
                UploadRequested.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    UploadWasCancelled = true;
                    throw;
                }
            }

            if (path == "/api/tracks" && RejectNextSearch)
            {
                RejectNextSearch = false;
                return new HttpResponseMessage(HttpStatusCode.BadRequest);
            }

            if (path == "/api/albums/users/owner" && FailAlbumLibrary)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            if (path == "/api/users/owner/listening-history" && ListeningHistoryDelay != null)
            {
                ListeningHistoryRequested.TrySetResult();
                await ListeningHistoryDelay.WaitAsync(cancellationToken);
            }

            string content;
            if (path.EndsWith("/stream", StringComparison.Ordinal))
            {
                StreamRequested.TrySetResult();
                if (StreamDelay != null)
                    await StreamDelay.WaitAsync(cancellationToken);
                content = "{\"manifestUrl\":\"https://media.test/manifest.m3u8\",\"ticket\":\"test-ticket\",\"expiresInSeconds\":60}";
            }
            else if (path == "/api/tracks/users/owner")
            {
                if (LibraryDelay != null)
                {
                    LibraryRequested.TrySetResult();
                    await LibraryDelay.WaitAsync(cancellationToken);
                }

                content = Page(TrackJson + "," + TrackJson
                    .Replace("ad2175f7-c6b8-48f0-97ac-a3b78e162176", "bd2175f7-c6b8-48f0-97ac-a3b78e162176")
                    .Replace("\"ownerUserId\":\"owner\"", "\"ownerUserId\":\"someone-else\""));
            }
            else
            {
                content = path switch
                {
                    "/api/tracks" => SearchPage,
                    "/api/likes" => Page(FailAlbumLibrary ? TrackJson : string.Empty),
                    "/api/playlists/users/owner" => Page(PlaylistJson),
                    "/api/playlists/11111111-1111-1111-1111-111111111111/tracks" =>
                        await GetPlaylistTracksAsync(cancellationToken),
                    "/api/likes/toggle" => "true",
                    "/api/users/owner/listening-history" => "[" + TrackJson + "]",
                    "/api/users/owner/listening-stats" => "{\"tracksThisWeek\":1,\"secondsThisWeek\":60,\"streakDays\":1}",
                    "/api/genres" or "/api/genres/available" or "/api/mixes" => "[]",
                    _ => Page(string.Empty)
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };
        }

        async Task<string> GetPlaylistTracksAsync(CancellationToken cancellationToken)
        {
            var delay = PlaylistDetailDelay;

            if (delay != null)
            {
                PlaylistDetailRequested.TrySetResult();
                await delay.Task.WaitAsync(cancellationToken);
            }

            return Page(TrackJson);
        }
    }
}
