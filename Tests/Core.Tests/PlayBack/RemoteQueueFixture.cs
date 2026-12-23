using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Hub;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;
using static Musify.Native.Core.Tests.PlayBack.RemoteQueueSnapshots;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class RemoteQueueFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            var authentication = new TestAuthentication(new AuthenticatedUser("first-user", "User"));
            var handler = new RemoteQueueHandler();
            using var http = new HttpClient(handler);
            var options = new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") };
            await using var client = new RemoteQueueClient(
                http,
                options,
                authentication,
                TestDevice.Create(),
                new NoPlayBackPresence(),
                NullLogger<RemoteQueueClient>.Instance);
            handler.Handle = (_, _, _) => Task.FromResult(Respond(Create(1, deviceId: null)));

            await client.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(
                client.Snapshot?.Version == 1 && !client.OwnsPlayBack,
                "Remote restore does not claim another device's playback");

            var commandBodies = new List<string>();
            var postCount = 0;
            handler.Handle = async (request, _, token) =>
            {
                commandBodies.Add(await request.Content!.ReadAsStringAsync(token));
                if (postCount++ == 0)
                    throw new HttpRequestException("Simulated uncertain delivery.");

                return Respond(Create(2, client.DeviceId));
            };

            await client.ExecuteAsync(
                new StartPlayBackOperation(new TrackPlayBackContext(TrackId), new BeginningPlayBackStart()),
                cancellationToken: TestContext.Current.CancellationToken);

            Check(commandBodies.Count == 2 && commandBodies[0] == commandBodies[1],
                "Uncertain playback delivery retries the identical command ID and payload");
            using (var document = JsonDocument.Parse(commandBodies[0]))
            {
                var root = document.RootElement;
                Check(
                    root.GetProperty("operation").GetProperty("type").GetString() == "Start"
                        && root.GetProperty("expectedVersion").GetInt64() == 1,
                    "Playback commands use the backend polymorphic contract and expected version");
            }

            postCount = 0;
            handler.Handle = (request, _, _) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Task.FromResult(Respond(Create(3, client.DeviceId)));

                postCount++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
            };

            var nextAccepted = await client.ExecuteAsync(
                new NextPlayBackOperation(EntryId),
                cancellationToken: TestContext.Current.CancellationToken);

            Check(!nextAccepted && postCount == 2 && client.Snapshot?.Version == 3,
                "Queue advancement retries once when only the progress changed");

            postCount = 0;
            handler.Handle = (request, _, _) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Task.FromResult(Respond(Create(4, deviceId: null)));

                postCount++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
            };

            var movedNextAccepted = await client.ExecuteAsync(
                new NextPlayBackOperation(EntryId),
                cancellationToken: TestContext.Current.CancellationToken);

            Check(!movedNextAccepted && postCount == 1 && client.Snapshot?.Version == 4,
                "Conflicted queue advancement is not replayed when another device took over");

            postCount = 0;
            handler.Handle = (request, _, _) =>
            {
                if (request.Method == HttpMethod.Get)
                    return Task.FromResult(Respond(Create(5, client.DeviceId)));

                return Task.FromResult(
                    postCount++ == 0
                        ? new HttpResponseMessage(HttpStatusCode.Conflict)
                        : Respond(Create(6, client.DeviceId)));
            };

            var seekAccepted = await client.ExecuteAsync(
                new SeekPlayBackOperation(EntryId, 10),
                cancellationToken: TestContext.Current.CancellationToken);

            Check(seekAccepted && postCount == 2 && client.Snapshot?.Version == 6,
                "Absolute playback controls retry once against refreshed state");

            postCount = 0;
            commandBodies.Clear();
            handler.Handle = async (request, _, token) =>
            {
                commandBodies.Add(await request.Content!.ReadAsStringAsync(token));
                if (postCount++ == 0)
                    throw new TaskCanceledException("Simulated HTTP timeout without caller cancellation.");

                return Respond(Create(7, client.DeviceId));
            };

            var timeoutRecovered = await client.ExecuteAsync(
                new SetPlayingPlayBackOperation(EntryId, IsPlaying: true),
                cancellationToken: TestContext.Current.CancellationToken);

            Check(timeoutRecovered && commandBodies.Count == 2 && commandBodies[0] == commandBodies[1],
                "HTTP timeout recovery preserves command identity");

            authentication.SetUser(new AuthenticatedUser("second-user", "User"));
            handler.Handle = (_, _, _) => Task.FromResult(Respond(Create(1, deviceId: null)));

            await client.RestoreAsync(cancellationToken: TestContext.Current.CancellationToken);

            Check(client.Snapshot?.Version == 1, "Changing account discards the previous account's queue version");

            var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            handler.Handle = async (_, _, token) =>
            {
                requestStarted.TrySetResult();
                await Task.Delay(Timeout.Infinite, token);
                throw new InvalidOperationException("The cancelled request unexpectedly resumed.");
            };

            var reload = client.ReloadAsync(cancellationToken: TestContext.Current.CancellationToken);
            await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(null);

            var cancelled = false;
            try
            {
                await reload.WaitAsync(TimeSpan.FromSeconds(3));
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Check(cancelled && client.Snapshot == null,
                "Sign-out cancels old-account queue requests and clears private snapshots");
        }
    }
}
