using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.PlayBack.Listening;
using Musify.Native.Core.PlayBack.Progress;
using Musify.Native.Core.PlayBack.Streams;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed class TrackPlayer(
        IMusifyApi api,
        IMediaPlayBack engine,
        NowPlaying nowPlaying,
        SessionState session,
        BackgroundWork background,
        IErrorReporter errors,
        TimeProvider timeProvider) : IDisposable
    {
        readonly TrackStreamResolver _streams = new TrackStreamResolver(api);

        readonly LatestRequest _start = new LatestRequest(session, timeProvider);

        readonly SeekTracker _seeks = new SeekTracker(timeProvider);

        readonly ListenTracker _listenTracker = new ListenTracker(
            background,
            new ApiListenProgressSink(api, errors),
            timeProvider);

        TrackViewModel? _preparedTrack;

        double _previewDurationSeconds;

        int _disposeStarted;

        public bool HasPreparedTrack => _preparedTrack != null;

        public bool IsPrepared(Guid? entryId) => entryId.HasValue && _preparedTrack?.QueueEntryId == entryId;

        public Task PrepareAudioAsync(CancellationToken cancellationToken) => engine.PrepareAsync(cancellationToken);

        public async Task PlayAsync(
            TrackViewModel track,
            double startPositionSeconds,
            CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            var result = await _start.RunAsync(
                (lease, token) => PlayStreamAsync(track, startPositionSeconds, lease.UserId == null, token),
                TimeSpan.Zero,
                cancellationToken);
            if (result.Error == null)
                return;

            nowPlaying.ShowPosition(startPositionSeconds);
            errors.Report(result.Error);
        }

        public void Resume() => engine.Resume();

        public void Pause()
        {
            engine.Pause();
            RequestListenFlush();
        }

        public void Seek(double positionSeconds)
        {
            _listenTracker.Interrupt();
            ShowRequestedPosition(positionSeconds);
            engine.Seek(positionSeconds);
        }

        public void ForgetPendingSeek() => _seeks.Complete();

        public void CancelStart() => _start.Cancel();

        public void Unload()
        {
            _preparedTrack = null;
            _seeks.Complete();
            engine.Stop();
            _listenTracker.Interrupt();
        }

        public void Discard()
        {
            CancelStart();
            Unload();
        }

        public bool TryObserve(MediaPlayBackState state)
        {
            nowPlaying.IsPlaying = state.IsPlaying;
            nowPlaying.DurationSeconds = ResolveDurationSeconds(state);
            if (!string.IsNullOrWhiteSpace(state.Error))
            {
                DiscardFailedStream();
                errors.ReportMessage(state.Error);

                return true;
            }

            if (_seeks.IsWaitingFor(state.PositionSeconds))
                return false;

            _seeks.Complete();
            _listenTracker.Observe(state);
            nowPlaying.ShowPosition(state.PositionSeconds);

            return true;
        }

        public void RequestListenFlush() => background.Run(FlushListenProgressAsync, "Flush listen progress");

        public Task FlushListenProgressAsync(CancellationToken cancellationToken) =>
            _listenTracker.FlushAsync(cancellationToken);

        public Task ResetListenTrackingAsync(CancellationToken cancellationToken) =>
            _listenTracker.ResetAsync(cancellationToken);

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return;

            _listenTracker.Dispose();
            engine.Dispose();
        }

        async Task PlayStreamAsync(
            TrackViewModel track,
            double startPositionSeconds,
            bool isAnonymous,
            CancellationToken cancellationToken)
        {
            errors.Clear();
            nowPlaying.CurrentTrack = track;
            RequestListenFlush();
            Unload();
            if (startPositionSeconds > 0)
                ShowRequestedPosition(startPositionSeconds);

            var stream = await _streams.ResolveAsync(track.Id, isAnonymous, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            _previewDurationSeconds = stream.PreviewDurationSeconds;
            _listenTracker.Begin(stream.ListenId);
            await engine.PlayAsync(stream.Address, stream.PreviewDurationSeconds, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (startPositionSeconds > 0)
                Seek(startPositionSeconds);

            _preparedTrack = track;
        }

        void DiscardFailedStream()
        {
            var lastPositionSeconds = nowPlaying.PositionSeconds;
            Discard();
            nowPlaying.ShowPosition(lastPositionSeconds);
        }

        void ShowRequestedPosition(double positionSeconds)
        {
            _seeks.Begin(positionSeconds, nowPlaying.PositionSeconds);
            nowPlaying.ShowPosition(positionSeconds);
        }

        double ResolveDurationSeconds(MediaPlayBackState state)
        {
            var catalogDurationSeconds = nowPlaying.CurrentTrack?.Track.Duration ?? 0;
            if (catalogDurationSeconds <= 0)
                return state.DurationSeconds;

            if (_previewDurationSeconds > 0)
                return Math.Min(catalogDurationSeconds, _previewDurationSeconds);

            return catalogDurationSeconds;
        }
    }
}
