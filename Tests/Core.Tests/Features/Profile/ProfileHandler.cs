using System.Net;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Features.Profile
{
    sealed class ProfileHandler : HttpMessageHandler
    {
        const string EmptyPage =
            """{"items":[],"pageNumber":1,"pageSize":50,"pageCount":0,"totalItemCount":0,"hasPreviousPage":false,"hasNextPage":false}""";

        public TaskCompletionSource ProfileARequested { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ProfileAGate { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ProfileBRequested { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ProfileBGate { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ProfileErrorRequested { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ProfileErrorGate { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource AccountStaleRequested { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource AccountStaleGate { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource AccountStaleErrorRequested { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource AccountStaleErrorGate { get; } =
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool FailProfileError { get; set; }

        public bool FailAccountStaleError { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/profile", StringComparison.Ordinal))
            {
                var userId = path.Split('/')[3];
                var gate = userId switch
                {
                    "profile-a" => (ProfileARequested, ProfileAGate),
                    "profile-b" => (ProfileBRequested, ProfileBGate),
                    "profile-error" => (ProfileErrorRequested, ProfileErrorGate),
                    "account-stale" => (AccountStaleRequested, AccountStaleGate),
                    "account-stale-error" => (AccountStaleErrorRequested, AccountStaleErrorGate),
                    _ => default
                };

                gate.Item1?.TrySetResult();
                if (gate.Item2 != null)
                    await gate.Item2.Task.WaitAsync(cancellationToken);
                if ((userId == "profile-error" && FailProfileError) ||
                    (userId == "account-stale-error" && FailAccountStaleError))
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                return TestResponses.JsonText($"{{\"id\":\"{userId}\",\"name\":\"{userId}\",\"createdAt\":\"1970-01-01T00:00:00Z\",\"followersCount\":4,\"followingCount\":2,\"isFollowing\":false,\"canViewFollowers\":true}}", statusCode: HttpStatusCode.OK);
            }

            if (path.StartsWith("/api/tracks/users/", StringComparison.Ordinal) ||
                path.StartsWith("/api/albums/users/", StringComparison.Ordinal) ||
                path.StartsWith("/api/playlists/users/", StringComparison.Ordinal))
                return TestResponses.JsonText(EmptyPage, statusCode: HttpStatusCode.OK);

            if (path.StartsWith("/api/users/target/follow", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.NoContent);

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
