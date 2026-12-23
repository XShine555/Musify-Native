using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class RemoteQueuePollingTests
    {
        [Fact]
        public async Task PollingReportsAnOutageOnceAndKeepsReloadingUntilCancelled()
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

            Assert.IsType<MusifyApiException>(Assert.Single(errors));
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
        public async Task TheSharedHttpClientIsNotReconfigured()
        {
            var requested = new List<Uri?>();
            var handler = new RemoteQueueHandler
            {
                Handle = (request, _, _) =>
                {
                    requested.Add(request.RequestUri);
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
                }
            };
            using var http = new HttpClient(handler);
            await using var remote = CreateRemote(http, new AuthenticatedUser("owner", "Owner"));

            await Assert.ThrowsAsync<MusifyApiException>(
                () => remote.ReloadAsync(TestContext.Current.CancellationToken));

            Assert.Null(http.BaseAddress);
            Assert.Equal(new Uri("https://musify.test/api/playback/queue"), Assert.Single(requested));
        }

        [Fact]
        public async Task ReloadingWhileSignedOutAsksToSignIn()
        {
            using var http = new HttpClient(new RemoteQueueHandler());
            await using var remote = CreateRemote(http, user: null);

            await Assert.ThrowsAsync<SignInRequiredException>(
                () => remote.ReloadAsync(TestContext.Current.CancellationToken));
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

        static RemoteQueueClient CreateRemote(HttpClient http, AuthenticatedUser? user) => new RemoteQueueClient(
            http,
            new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
            new TestAuthentication(user),
            TestDevice.Create(),
            new NoPlayBackPresence(),
            NullLogger<RemoteQueueClient>.Instance);
    }
}
