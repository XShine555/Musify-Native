using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class ListenTrackerTests
    {
        static BackgroundWork CreateBackground() => new(NullLogger<BackgroundWork>.Instance);

        static readonly Guid _listenId = Guid.Parse("11000000-0000-0000-0000-000000000001");

        [Fact]
        public async Task CountsContinuousAudibleTimeAndIgnoresPausedIntervals()
        {
            var clock = 0d;
            var submitted = new List<(Guid Id, double Seconds)>();
            var tracker = new ListenTracker(CreateBackground(),
                (id, seconds) =>
                {
                    submitted.Add((id, seconds));
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 2;
            tracker.Observe(new MediaPlaybackState(true, 2, 200, Error: null));
            clock = 3;
            tracker.Observe(new MediaPlaybackState(false, 2, 200, Error: null));
            clock = 10;
            tracker.Observe(new MediaPlaybackState(true, 20, 200, Error: null));
            clock = 11;
            tracker.Observe(new MediaPlaybackState(true, 21, 200, Error: null));

            await tracker.FlushAsync();

            Assert.Equal(new[] { (_listenId, 3d) }, submitted);
        }

        [Fact]
        public async Task SeekBeyondTheContinuityLimitIsNotCounted()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 1;
            tracker.Observe(new MediaPlaybackState(true, 10, 200, Error: null));

            await tracker.FlushAsync();

            Assert.Empty(submitted);
        }

        [Fact]
        public async Task WallClockLimitsPositionAdvancesThatRunAhead()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 1;
            tracker.Observe(new MediaPlaybackState(true, 2.5, 200, Error: null));

            await tracker.FlushAsync();

            Assert.Equal(new double[] { 1 }, submitted);
        }

        [Fact]
        public async Task FlushSubmitsOnlyTimeNotYetAcknowledged()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 2;
            tracker.Observe(new MediaPlaybackState(true, 2, 200, Error: null));
            await tracker.FlushAsync();
            await tracker.FlushAsync();

            clock = 4;
            tracker.Observe(new MediaPlaybackState(true, 4, 200, Error: null));
            await tracker.FlushAsync();

            Assert.Equal(new double[] { 2, 4 }, submitted);
        }

        [Fact]
        public async Task FailedSubmissionIsReportedAndRetriedWithTheSameCumulativeTotal()
        {
            var clock = 0d;
            var attempts = new List<double>();
            var errors = new List<Exception>();
            var fail = true;
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    attempts.Add(seconds);
                    if (fail)
                        throw new HttpRequestException("offline");

                    return Task.CompletedTask;
                },
                errors.Add,
                () => clock);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 2;
            tracker.Observe(new MediaPlaybackState(true, 2, 200, Error: null));
            await tracker.FlushAsync();

            fail = false;
            await tracker.FlushAsync();

            Assert.Equal(new double[] { 2, 2 }, attempts);
            var error = Assert.Single(errors);
            Assert.IsType<HttpRequestException>(error);
        }

        [Fact]
        public async Task BeginWithoutAListenIdTracksNothing()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(null);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 5;
            tracker.Observe(new MediaPlaybackState(true, 5, 200, Error: null));

            await tracker.FlushAsync();

            Assert.Empty(submitted);
        }

        [Fact]
        public async Task ResetDropsPendingSessions()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 2;
            tracker.Observe(new MediaPlaybackState(true, 2, 200, Error: null));

            await tracker.ResetAsync();
            await tracker.FlushAsync();

            Assert.Empty(submitted);
        }

        [Fact]
        public void ObservingForThirtySecondsFlushesWithoutAnExplicitFlush()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 1;
            tracker.Observe(new MediaPlaybackState(true, 1, 200, Error: null));
            Assert.Empty(submitted);

            clock = 31;
            tracker.Observe(new MediaPlaybackState(true, 2, 200, Error: null));

            Assert.Equal(new double[] { 2 }, submitted);
        }

        [Fact]
        public async Task InterruptBeforeAPositionChangeSkipsTheNextStep()
        {
            var clock = 0d;
            var submitted = new List<double>();
            var tracker = new ListenTracker(CreateBackground(),
                (_, seconds) =>
                {
                    submitted.Add(seconds);
                    return Task.CompletedTask;
                },
                elapsedSeconds: () => clock,
                reportError: null);

            tracker.Begin(_listenId);
            tracker.Observe(new MediaPlaybackState(true, 0, 200, Error: null));
            clock = 1;
            tracker.Interrupt();
            tracker.Observe(new MediaPlaybackState(true, 1, 200, Error: null));

            await tracker.FlushAsync();

            Assert.Empty(submitted);
        }
    }
}
