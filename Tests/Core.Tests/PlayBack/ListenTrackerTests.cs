using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Listening;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class ListenTrackerTests
    {
        sealed class RecordingSink : IListenProgressSink
        {
            public List<(Guid Id, double Seconds)> Submitted { get; } = [];

            public List<Exception> Failures { get; } = [];

            public bool ShouldFail { get; set; }

            public Task SubmitAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken)
            {
                Submitted.Add((listenId, playedSeconds));
                if (ShouldFail)
                    throw new HttpRequestException("offline");

                return Task.CompletedTask;
            }

            public void ReportFailure(Exception exception) => Failures.Add(exception);
        }

        static readonly Guid _listenId = Guid.Parse("11000000-0000-0000-0000-000000000001");

        static BackgroundWork CreateBackground() => new(NullLogger<BackgroundWork>.Instance);

        static MediaPlayBackState Playing(double positionSeconds) =>
            new MediaPlayBackState(true, positionSeconds, 200, Error: null);

        static MediaPlayBackState Paused(double positionSeconds) =>
            new MediaPlayBackState(false, positionSeconds, 200, Error: null);

        static void Advance(FakeTimeProvider time, double seconds) => time.Advance(TimeSpan.FromSeconds(seconds));

        [Fact]
        public async Task CountsContinuousAudibleTimeAndIgnoresPausedIntervals()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 2);
            tracker.Observe(Playing(2));
            Advance(time, 1);
            tracker.Observe(Paused(2));
            Advance(time, 7);
            tracker.Observe(Playing(20));
            Advance(time, 1);
            tracker.Observe(Playing(21));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { (_listenId, 3d) }, sink.Submitted);
        }

        [Fact]
        public async Task SeekBeyondTheContinuityLimitIsNotCounted()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 1);
            tracker.Observe(Playing(10));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Empty(sink.Submitted);
        }

        [Fact]
        public async Task WallClockLimitsPositionAdvancesThatRunAhead()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 1);
            tracker.Observe(Playing(2.5));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { (_listenId, 1d) }, sink.Submitted);
        }

        [Fact]
        public async Task ProgressExcludesSeeksAndPausedTimeTogether()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 1);
            tracker.Observe(Playing(1));
            tracker.Interrupt();
            Advance(time, 1);
            tracker.Observe(Playing(200));
            Advance(time, 1);
            tracker.Observe(Paused(201));
            Advance(time, 1);
            tracker.Observe(Playing(201));
            Advance(time, 1);
            tracker.Observe(Playing(202));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { (_listenId, 2d) }, sink.Submitted);
        }

        [Fact]
        public async Task FlushSubmitsOnlyTimeNotYetAcknowledged()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 2);
            tracker.Observe(Playing(2));
            await tracker.FlushAsync(TestContext.Current.CancellationToken);
            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Advance(time, 2);
            tracker.Observe(Playing(4));
            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { 2d, 4d }, sink.Submitted.Select(entry => entry.Seconds));
        }

        [Fact]
        public async Task FailedSubmissionIsReportedAndRetriedWithTheSameCumulativeTotal()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink { ShouldFail = true };
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 2);
            tracker.Observe(Playing(2));
            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            sink.ShouldFail = false;
            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Equal(new[] { 2d, 2d }, sink.Submitted.Select(entry => entry.Seconds));
            Assert.IsType<HttpRequestException>(Assert.Single(sink.Failures));
        }

        [Fact]
        public async Task CancelledFlushIsNotReportedAsAFailure()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), new CancellingSink(sink), time);
            using var cancellation = new CancellationTokenSource();

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 2);
            tracker.Observe(Playing(2));
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tracker.FlushAsync(cancellation.Token));

            Assert.Empty(sink.Failures);
        }

        [Fact]
        public async Task BeginWithoutAListenIdTracksNothing()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(null);
            tracker.Observe(Playing(0));
            Advance(time, 5);
            tracker.Observe(Playing(5));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Empty(sink.Submitted);
        }

        [Fact]
        public async Task ResetDropsPendingSessions()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 2);
            tracker.Observe(Playing(2));

            await tracker.ResetAsync(TestContext.Current.CancellationToken);
            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Empty(sink.Submitted);
        }

        [Fact]
        public void ObservingForThirtySecondsFlushesWithoutAnExplicitFlush()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 1);
            tracker.Observe(Playing(1));
            Assert.Empty(sink.Submitted);

            Advance(time, 30);
            tracker.Observe(Playing(2));

            Assert.Equal(new[] { (_listenId, 2d) }, sink.Submitted);
        }

        [Fact]
        public async Task InterruptBeforeAPositionChangeSkipsTheNextStep()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            Advance(time, 1);
            tracker.Interrupt();
            tracker.Observe(Playing(1));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            Assert.Empty(sink.Submitted);
        }

        [Fact]
        public async Task TimeComesFromTheTimeProviderNotTheSystemClock()
        {
            var time = new FakeTimeProvider();
            var sink = new RecordingSink();
            var tracker = new ListenTracker(CreateBackground(), sink, time);

            tracker.Begin(_listenId);
            tracker.Observe(Playing(0));
            tracker.Observe(Playing(2));

            await tracker.FlushAsync(TestContext.Current.CancellationToken);

            // No fake time passed between the observations, so the wall clock allows no audible time at all.
            Assert.Empty(sink.Submitted);
        }

        sealed class CancellingSink(RecordingSink inner) : IListenProgressSink
        {
            public Task SubmitAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return inner.SubmitAsync(listenId, playedSeconds, cancellationToken);
            }

            public void ReportFailure(Exception exception) => inner.ReportFailure(exception);
        }
    }
}
