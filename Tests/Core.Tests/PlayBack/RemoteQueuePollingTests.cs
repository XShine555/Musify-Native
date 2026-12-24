using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Users;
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
            await using var remote = TestRemoteQueue.Create(http, authentication);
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
            await using var remote = TestRemoteQueue.Create(http, authentication);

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
            await using var remote = TestRemoteQueue.Create(http, authentication);

            await Assert.ThrowsAsync<ArgumentNullException>(
                () => remote.ExecuteAsync(null!, cancellationToken: TestContext.Current.CancellationToken));

            http.Dispose();
        }

        [Fact]
        public async Task ASnapshotListenerCanReadTheQueueFromAnotherThread()
        {
            using var http = new HttpClient(new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(RemoteQueueSnapshots.Respond(RemoteQueueSnapshots.Create(1, null)))
            });
            await using var remote = CreateRemote(http, new AuthenticatedUser("owner", "Owner"));
            var wasReadable = false;
            remote.SnapshotChanged += () =>
            {
                var reading = Task.Run(() => remote.Snapshot);
                wasReadable = SpinWait.SpinUntil(() => reading.IsCompleted, TimeSpan.FromSeconds(5));
            };

            await remote.ReloadAsync(TestContext.Current.CancellationToken);

            Assert.True(wasReadable);
        }

        [Fact]
        public async Task RenewingTheSameAccountKeepsItsQueue()
        {
            using var http = new HttpClient(new RemoteQueueHandler
            {
                Handle = (_, _, _) => Task.FromResult(RemoteQueueSnapshots.Respond(RemoteQueueSnapshots.Create(1, null)))
            });
            var authentication = new TestAuthentication(new AuthenticatedUser("owner", "Owner"));
            await using var remote = TestRemoteQueue.Create(http, authentication);
            await remote.ReloadAsync(TestContext.Current.CancellationToken);
            var resets = 0;
            remote.SessionReset += () => resets++;

            authentication.SetUser(new AuthenticatedUser("owner", "New name"));

            Assert.NotNull(remote.Snapshot);
            Assert.Equal(0, resets);

            authentication.SetUser(new AuthenticatedUser("other", "Other"));

            Assert.Null(remote.Snapshot);
            Assert.Equal(1, resets);
        }

        static RemoteQueueClient CreateRemote(HttpClient http, AuthenticatedUser? user) => TestRemoteQueue.Create(http, new TestAuthentication(user));
    }
}
