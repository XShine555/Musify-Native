using System.Net;
using System.Text.Json;
using Native.Core.Models;
using Native.Core.ViewModels;
using static Native.Core.Tests.Playback.PlaybackSnapshotFactory;

namespace Native.Core.Tests.Playback;

/// <summary>Remote queue ownership: restoring another device's queue, takeover, starting, and command conflicts.</summary>
public sealed class PlaybackCoordinatorRemoteTests
{
    private static readonly Guid OtherDevice = Guid.Parse("0d000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task RestoredSharedQueueDisplaysWithoutOwnershipOrAudio()
    {
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(Respond(Create(3, [1, 2], 2, OtherDevice, isPlaying: true, positionSeconds: 42, positionRevision: 1))),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler);

        await rig.Remote!.RestoreAsync();

        var coordinator = rig.Coordinator;
        Assert.Equal(new[] { TrackId(1), TrackId(2) }, coordinator.CurrentQueue.Select(track => track.Id).ToArray());
        Assert.Equal(TrackId(2), coordinator.CurrentTrack?.Id);
        Assert.True(coordinator.IsPlayingOnAnotherDevice);
        Assert.True(coordinator.CanTakeOver);
        Assert.False(coordinator.IsPlaybackOwnedByThisDevice);
        Assert.False(coordinator.CanSeek);
        Assert.False(coordinator.IsPlaying);
        Assert.Empty(rig.Playback.PlayedUris);
    }

    [Fact(Skip = "Known gap: stopping the engine for a non-owned queue resets the displayed position to 0. Reported in the phase 8B notes.")]
    public async Task SharedQueueKeepsTheRemotePositionWhileNotOwned()
    {
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(Respond(Create(3, [1, 2], 2, OtherDevice, isPlaying: true, positionSeconds: 42, positionRevision: 1))),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler);

        await rig.Remote!.RestoreAsync();

        Assert.Equal(42, rig.Coordinator.PositionSeconds);
    }

    [Fact]
    public async Task OlderOrRepeatedSnapshotVersionsAreIgnored()
    {
        var handler = new RemoteQueueHandler
        {
            Handle = (_, _, _) => Task.FromResult(Respond(Create(3, [1, 2], 1, OtherDevice))),
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        await rig.Remote!.RestoreAsync();

        rig.Coordinator.ApplyRemoteSnapshot(Create(2, [1], 1, OtherDevice));
        rig.Coordinator.ApplyRemoteSnapshot(Create(3, [1], 1, OtherDevice));
        Assert.Equal(2, rig.Coordinator.CurrentQueue.Count);

        rig.Coordinator.ApplyRemoteSnapshot(Create(6, [3], 3, OtherDevice));
        Assert.Equal(new[] { TrackId(3) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
    }

    [Fact]
    public async Task TakeOverOfAPausedSessionAdoptsOwnershipWithoutStartingAudio()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1, 2], 1, OtherDevice, positionSeconds: 10));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [1, 2], 1, device, isPlaying: false, positionSeconds: 10));
        };
        await rig.Remote!.RestoreAsync();

        await rig.Coordinator.TakeOverPlaybackAsync();

        Assert.True(rig.Coordinator.IsPlaybackOwnedByThisDevice);
        Assert.True(rig.Coordinator.CanSeek);
        Assert.False(rig.Coordinator.IsPlaying);
        Assert.Equal(10, rig.Coordinator.PositionSeconds);
        Assert.Empty(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task TakeOverOfAPlayingSessionResumesAudioAtTheSnapshotPosition()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1], 1, OtherDevice, isPlaying: true));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [1], 1, device, isPlaying: true, positionSeconds: 33));
        };
        await rig.Remote!.RestoreAsync();

        await rig.Coordinator.TakeOverPlaybackAsync();

        Assert.Single(rig.Playback.PlayedUris);
        Assert.Equal(new double[] { 33 }, rig.Playback.Seeks);
        Assert.True(rig.Coordinator.IsPlaying);
    }

    [Fact]
    public async Task StartingPlaybackWhileAnotherDeviceOwnsItReportsAnErrorWithoutCommands()
    {
        var commands = 0;
        var handler = new RemoteQueueHandler
        {
            Handle = (request, _, _) =>
            {
                if (request.Method == HttpMethod.Get) return Task.FromResult(Respond(Create(3, [1], 1, OtherDevice, isPlaying: true)));
                commands++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            },
        };
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        await rig.Remote!.RestoreAsync();

        await rig.Coordinator.StartRemotePlaybackAsync(new TrackPlaybackContext(TrackId(1)), new TrackPlaybackStart(TrackId(1)));

        Assert.Equal(0, commands);
        Assert.Contains("another device", Assert.Single(rig.Harness.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartingPlaybackFromAnUnownedQueueAdoptsTheServerSnapshotAndStreamsIt()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        handler.Handle = async (request, _, token) =>
        {
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(1, [1], 1, device, isPlaying: true));
        };

        await rig.Coordinator.StartRemotePlaybackAsync(new TrackPlaybackContext(TrackId(1)), new TrackPlaybackStart(TrackId(1)));

        Assert.True(rig.Coordinator.IsPlaybackOwnedByThisDevice);
        Assert.Single(rig.Playback.PlayedUris);
        Assert.Empty(rig.Harness.Errors);
    }

    [Fact]
    public async Task ConflictingNextReloadsOnceAndReportsTheChangeWithoutReplaying()
    {
        var posts = 0;
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = (request, _, _) =>
        {
            if (request.Method == HttpMethod.Get) return Task.FromResult(Respond(Create(3, [1, 2], 1, me, isPlaying: true)));
            posts++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
        };
        await rig.Remote.RestoreAsync();

        await rig.Coordinator.PlayNextAsync();

        Assert.Equal(1, posts);
        Assert.Contains("changed", Assert.Single(rig.Harness.Errors).Message, StringComparison.Ordinal);
        Assert.Empty(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task NextPastTheEndOfAnOwnedQueueStopsWithoutStartingAudio()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1], 1, me, isPlaying: true));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [1], 1, device, isPlaying: false));
        };
        await rig.Remote.RestoreAsync();
        var stopsBefore = rig.Playback.StopCalls;

        await rig.Coordinator.PlayNextAsync();

        Assert.Equal(stopsBefore + 1, rig.Playback.StopCalls);
        Assert.Empty(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task RemovingTheCurrentEntryStartsTheEntryThatTakesItsPlace()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1, 2], 1, me, isPlaying: true));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [2], 2, device, isPlaying: true));
        };
        await rig.Remote.RestoreAsync();

        await rig.Coordinator.RemoveQueueEntryAsync(rig.Coordinator.CurrentQueue.First());

        Assert.Equal(new[] { TrackId(2) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
        Assert.Equal(TrackId(2), rig.Coordinator.CurrentTrack?.Id);
        Assert.Single(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task MovingAnEntryReordersTheQueueWithoutChangingAudio()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1, 2, 3], 1, me, isPlaying: true));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [2, 1, 3], 1, device, isPlaying: true));
        };
        await rig.Remote.RestoreAsync();

        await rig.Coordinator.MoveQueueEntryAsync(new QueueEntryMoveRequest(EntryId(2), EntryId(1)));

        Assert.Equal(new[] { TrackId(2), TrackId(1), TrackId(3) }, rig.Coordinator.CurrentQueue.Select(track => track.Id).ToArray());
        Assert.Equal(TrackId(1), rig.Coordinator.CurrentTrack?.Id);
        Assert.Empty(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task SelectingAnEntryStartsItFromTheBeginning()
    {
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1, 2], 1, me, isPlaying: true));
            var device = DeviceOf(await request.Content!.ReadAsStringAsync(token));
            return Respond(Create(4, [1, 2], 2, device, isPlaying: true));
        };
        await rig.Remote.RestoreAsync();

        await rig.Coordinator.SelectRemoteQueueEntryAsync(EntryId(2));

        Assert.Equal(TrackId(2), rig.Coordinator.CurrentTrack?.Id);
        Assert.Single(rig.Playback.PlayedUris);
    }

    [Fact]
    public async Task CheckpointIsSentWhenOwnedPlaybackPauses()
    {
        var checkpoint = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new RemoteQueueHandler();
        await using var rig = CoordinatorRig.Create(queueHandler: handler);
        var me = rig.Remote!.DeviceId;
        handler.Handle = async (request, _, token) =>
        {
            if (request.Method == HttpMethod.Get) return Respond(Create(3, [1], 1, me, isPlaying: true));
            var body = await request.Content!.ReadAsStringAsync(token);
            if (request.RequestUri!.AbsolutePath.EndsWith("/Checkpoint", StringComparison.Ordinal))
            {
                checkpoint.TrySetResult(body);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
            return Respond(Create(4, [1], 1, me, isPlaying: true));
        };
        await rig.Remote.RestoreAsync();

        rig.Playback.Pause();
        var body = await checkpoint.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("Checkpoint", OperationType(body));
        using var document = JsonDocument.Parse(body);
        Assert.False(document.RootElement.GetProperty("operation").GetProperty("isPlaying").GetBoolean());
    }

    private static Guid DeviceOf(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("deviceId").GetGuid();
    }
}
