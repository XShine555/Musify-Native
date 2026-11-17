using System.Net;
using Native.Core.Models;
using Native.Core.Tests.Support;
using static Native.Core.Tests.Playback.PlaybackSnapshotFactory;

namespace Native.Core.Tests.Playback;

/// <summary>
/// Remote updates reach the coordinator through the UI dispatcher, account changes reset it, and polling and
/// errors are reported without starting audio.
/// </summary>
public sealed class PlaybackCoordinatorDispatchTests
{
    [Fact]
    public async Task ExternalSnapshotsAreAppliedOnlyWhenTheDispatcherRuns()
    {
        var dispatcher = new QueuedDispatcher();
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(Respond(Create(3, [1, 2], 1, Guid.NewGuid()))),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler, dispatcher: dispatcher);

        await rig.Remote!.RestoreAsync();
        Assert.Equal(1, dispatcher.PendingCount);
        Assert.Empty(rig.Coordinator.Queue);

        dispatcher.RunPending();

        Assert.Equal(2, rig.Coordinator.Queue.Count);
    }

    [Fact]
    public async Task AccountChangeResetsTheRemoteQueueOnTheDispatcher()
    {
        var dispatcher = new QueuedDispatcher();
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(Respond(Create(3, [1, 2], 1, Guid.NewGuid(), isPlaying: true))),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler, dispatcher: dispatcher);
        await rig.Remote!.RestoreAsync();
        dispatcher.RunPending();

        rig.Authentication.SetUser(new AuthenticatedUser("second-owner", "Second"));

        Assert.Equal(1, rig.Harness.RemoteSessionResets);
        Assert.Equal(1, dispatcher.PendingCount);
        dispatcher.RunPending();
        Assert.Empty(rig.Coordinator.Queue);
        Assert.Null(rig.Coordinator.CurrentTrack);
        Assert.False(rig.Coordinator.IsPlaying);
    }

    [Fact]
    public async Task RemoteRestoreFailureIsReportedThroughTheDispatcher()
    {
        var dispatcher = new QueuedDispatcher();
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler, dispatcher: dispatcher);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => rig.Remote!.RestoreAsync());

        Assert.Empty(rig.Harness.Errors);
        dispatcher.RunPending();
        Assert.Same(error, Assert.Single(rig.Harness.Errors));
    }

    [Fact]
    public async Task PollingWaitsForItsIntervalAndStopsWhenCancelled()
    {
        var requests = 0;
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) =>
            {
                requests++;
                return Task.FromResult(Respond(Create(1, [1], 1, Guid.NewGuid())));
            },
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        using var cancellation = new CancellationTokenSource();

        rig.Coordinator.StartRemotePolling(cancellation.Token);
        cancellation.Cancel();

        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task PollingWithoutARemoteQueueIsANoOp()
    {
        await using var rig = CoordinatorRig.Create();

        rig.Coordinator.StartRemotePolling(CancellationToken.None);

        Assert.False(rig.Coordinator.HasRemoteQueue);
        Assert.Empty(rig.Harness.Errors);
    }

    [Fact]
    public async Task OwnershipPropertiesReflectTheRemoteQueueWithoutAQueue()
    {
        await using var rig = CoordinatorRig.Create();

        Assert.True(rig.Coordinator.IsPlaybackOwnedByThisDevice);
        Assert.False(rig.Coordinator.IsPlayingOnAnotherDevice);
        Assert.False(rig.Coordinator.CanTakeOver);
        Assert.False(rig.Coordinator.CanSeek);
    }
}
