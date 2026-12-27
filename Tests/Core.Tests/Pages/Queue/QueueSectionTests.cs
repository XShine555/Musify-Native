using System.Text.Json;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Tests.PlayBack;
using Musify.Native.Core.ViewModels;
using static Musify.Native.Core.Tests.PlayBack.PlayBackSnapshotFactory;

namespace Musify.Native.Core.Tests.Pages.Queue
{
    public sealed class QueueSectionTests
    {
        [Fact]
        public async Task UpcomingRowsShowEachSectionUnderItsHeader()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            handler.Handle = (_, _, _) => Task.FromResult(Respond(Sectioned(rig.Remote.DeviceId)));

            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            Assert.Equal(
                [
                    UiText.NextInQueue,
                    "Queued track 2",
                    "Next from: Blue",
                    "Queued track 3",
                    UiText.Autoplay,
                    "Queued track 4"
                ],
                queue.UpcomingRows.Select(Describe));
            Assert.Equal("1 song added to the queue", queue.UpcomingSummary);
            Assert.True(queue.IsAutoplayEnabled);
            Assert.True(queue.ClearUpcomingCommand.CanExecute(null));
        }

        [Fact]
        public async Task AMixIsNamedWithTheTextOfTheAppAndNotOfTheServer()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            var snapshot = Sectioned(rig.Remote.DeviceId);
            var mix = snapshot with
            {
                ContextTitle = "Descubrimiento",
                State = snapshot.State with { Context = new MixPlayBackContext(Guid.NewGuid()) }
            };
            handler.Handle = (_, _, _) => Task.FromResult(Respond(mix));

            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            Assert.Contains(UiText.NextFromYourMix, queue.UpcomingRows.Select(Describe));
        }

        [Fact]
        public async Task AServerWithoutSectionsShowsPriorityEntriesAsManualAndNoAutoplay()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            var snapshot = Create(rig.Remote.DeviceId, [1, 2, 3]);
            var items = snapshot.State.Items
                .Select(item => item with { IsPriority = item.Id == EntryId(2) })
                .ToArray();
            handler.Handle = (_, _, _) => Task.FromResult(Respond(snapshot with { State = snapshot.State with { Items = items } }));

            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            Assert.Equal(
                [UiText.NextInQueue, "Queued track 2", UiText.NextUp, "Queued track 3"],
                queue.UpcomingRows.Select(Describe));
            Assert.False(queue.ToggleAutoplayCommand.CanExecute(null));
        }

        [Fact]
        public async Task TogglingAutoplaySendsTheOppositeSetting()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            var bodies = Answer(handler, rig.Remote.DeviceId);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            await queue.ToggleAutoplayCommand.ExecuteAsync(null);

            using var document = JsonDocument.Parse(bodies.Single());
            var change = document.RootElement.GetProperty("operation").GetProperty("changes")[0];
            Assert.Equal("Autoplay", change.GetProperty("type").GetString());
            Assert.False(change.GetProperty("autoplay").GetBoolean());
        }

        [Theory]
        [InlineData(2, "MoveToEnd")]
        [InlineData(3, "Insert")]
        [InlineData(4, "Insert")]
        public async Task AddingAQueueRowMovesOnlyManualEntries(int row, string expectedOperation)
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            var bodies = Answer(handler, rig.Remote.DeviceId);
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);
            var track = queue.Upcoming.Single(candidate => candidate.QueueEntryId == EntryId(row));

            await queue.AddToQueueCommand.ExecuteAsync(track);

            Assert.Equal(expectedOperation, OperationType(bodies.Single()));
        }

        [Fact]
        public async Task AnEntryThatChangesSectionIsShownInItsNewOne()
        {
            var handler = new RemoteQueueHandler();
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: handler, dispatcher: null, server: null);
            var queue = rig.CreateQueueViewModel();
            var snapshot = Sectioned(rig.Remote.DeviceId);
            handler.Handle = (_, _, _) => Task.FromResult(Respond(snapshot));
            await rig.Remote.RestoreAsync(TestContext.Current.CancellationToken);

            var items = snapshot.State.Items
                .Select(item => item.Id == EntryId(3) ? item with { Section = PlayBackQueueSection.Manual } : item)
                .ToArray();
            rig.RemotePlayBack.ApplySnapshot(
                snapshot with { Version = snapshot.Version + 1, State = snapshot.State with { Items = items } });

            Assert.Equal(
                [UiText.NextInQueue, "Queued track 2", "Queued track 3", UiText.Autoplay, "Queued track 4"],
                queue.UpcomingRows.Select(Describe));
        }

        static string Describe(object row) => row switch
        {
            UpcomingSectionHeader header => header.Title,
            UpcomingAutoplayHeader => UiText.Autoplay,
            TrackViewModel track => track.Title,
            _ => throw new InvalidOperationException("Unexpected queue row.")
        };

        static List<string> Answer(RemoteQueueHandler handler, Guid device)
        {
            var bodies = new List<string>();
            handler.Handle = async (request, _, token) =>
            {
                if (request.Method != HttpMethod.Get && request.Content != null)
                    bodies.Add(await request.Content.ReadAsStringAsync(token));

                return Respond(Sectioned(device) with { Version = 3 + bodies.Count });
            };

            return bodies;
        }

        static PlayBackSnapshot Sectioned(Guid device)
        {
            var snapshot = Create(device, [1, 2, 3, 4]);
            var sections = new[]
            {
                PlayBackQueueSection.Context,
                PlayBackQueueSection.Manual,
                PlayBackQueueSection.Context,
                PlayBackQueueSection.Autoplay
            };
            var items = snapshot.State.Items
                .Select((item, index) => item with { Section = sections[index] })
                .ToArray();

            return snapshot with
            {
                ContextTitle = "Blue",
                State = snapshot.State with
                {
                    Items = items,
                    Context = new AlbumPlayBackContext(Guid.NewGuid()),
                    IsAutoplayEnabled = true
                }
            };
        }

        static PlayBackSnapshot Create(Guid device, IReadOnlyList<int> entries) => PlayBackSnapshotFactory.Create(
            version: 3,
            entries,
            current: 1,
            device,
            isPlaying: false,
            positionSeconds: 0,
            positionRevision: 0,
            shuffle: false,
            repeat: PlayBackRepeatMode.Off);
    }
}
