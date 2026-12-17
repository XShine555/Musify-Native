using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class RemoteQueuePollingTests
    {
        [Fact]
        public async Task PollingReportsFailuresAndKeepsReloadingUntilCancelled()
        {
            var requests = 0;
            var reachedFour = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = new RemoteQueueHandler
            {
                Handle = (_, _, _) =>
                {
                    requests++;
                    if (requests == 4)
                        reachedFour.TrySetResult();

                    return Task.FromResult(
                        requests <= 2
                            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                            : Respond(
                                Create(
                                    requests,
                                    [1],
                                    1,
                                    null,
                                    isPlaying: false,
                                    positionSeconds: 0,
                                    positionRevision: 0,
                                    shuffle: false,
                                    repeat: PlayBackRepeatMode.Off)));
                },
            };

            using var http = new HttpClient(handler);
            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            await using var remote = new RemoteQueueClient(
                http,
                new Musify.Native.Core.Api.Http.MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);
            var errors = new List<Exception>();
            remote.Error += errors.Add;
            using var cancellation = new CancellationTokenSource();

            var polling = remote.StartPollingAsync(TimeSpan.FromMilliseconds(5), cancellation.Token);
            await reachedFour.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            await polling.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal(2, errors.Count);
            Assert.All(errors, error => Assert.IsType<HttpRequestException>(error));
            Assert.NotNull(remote.Snapshot);
        }

        [Fact]
        public async Task PollingRejectsANonPositiveInterval()
        {
            var http = new HttpClient(new RemoteQueueHandler());
            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            await using var remote = new RemoteQueueClient(
                http,
                new Musify.Native.Core.Api.Http.MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => remote.StartPollingAsync(TimeSpan.Zero, cancellationToken: TestContext.Current.CancellationToken));

            http.Dispose();
        }

        [Fact]
        public async Task ExecutingNullOperationIsRejected()
        {
            var http = new HttpClient(new RemoteQueueHandler());
            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            await using var remote = new RemoteQueueClient(
                http,
                new Musify.Native.Core.Api.Http.MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);

            await Assert.ThrowsAsync<ArgumentNullException>(
                () => remote.ExecuteAsync(null!, cancellationToken: TestContext.Current.CancellationToken));

            http.Dispose();
        }
    }
}
