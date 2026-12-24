using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Listening;
using Musify.Native.Core.PlayBack.Progress;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Streams;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator : ObservableObject, IAsyncDisposable, ILibraryPlayBack
    {
        const double TrackEndToleranceSeconds = 0.25;

        static readonly TimeSpan _remoteCheckpointInterval = TimeSpan.FromSeconds(15);

        readonly IMediaPlayBack _playBack;

        readonly SessionState _session;

        readonly IRemoteQueue _remoteQueue;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly TimeProvider _timeProvider;

        readonly ILogger<PlayBackCoordinator> _logger;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        readonly IPlayBackSourceProvider _sources;

        readonly IQueueTrackFactory _queueTracks;

        readonly ITrackActions _queueRowActions;

        readonly ListenTracker _listenTracker;

        readonly TrackStreamResolver _streams;

        readonly LatestRequest _start;

        readonly PlayBackQueue _queue;

        readonly SeekTracker _seeks;

        readonly RemotePlayBackClock _remoteClock;

        readonly RemoteSnapshotTracker _remoteSnapshots = new RemoteSnapshotTracker();

        readonly RemoteQueuePolling _remotePolling;

        TrackViewModel? _currentTrack;

        double _positionSeconds;

        int _disposeStarted;

        DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;

        double _previewDurationSeconds;

        Guid? _preparedPlayBackEntryId;

        Guid? _playedEntryId;

        public PlayBackCoordinator(
            IMusifyApi api,
            IMediaPlayBack playBack,
            SessionState session,
            IRemoteQueue remoteQueue,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            IErrorReporter errors,
            ILoadingScope loading,
            IPlayBackSourceProvider sources,
            IQueueTrackFactory queueTracks,
            ITrackLikes likes,
            IRandomSource random,
            TimeProvider timeProvider,
            ILogger<PlayBackCoordinator> logger)
        {
            _timeProvider = timeProvider;
            _logger = logger;
            _playBack = playBack;
            _session = session;
            _remoteQueue = remoteQueue;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _errors = errors;
            _loading = loading;
            _sources = sources;
            _queueTracks = queueTracks;
            _queueRowActions = new QueueRowActions(this, likes);
            _streams = new TrackStreamResolver(api);
            _start = new LatestRequest(session, timeProvider);
            _queue = new PlayBackQueue(random);
            _seeks = new SeekTracker(timeProvider);
            _remoteClock = new RemotePlayBackClock(timeProvider);
            _remotePolling = new RemoteQueuePolling(remoteQueue, logger);
            Devices = new PlayBackDeviceDirectory(remoteQueue.DeviceId);
            _listenTracker = new ListenTracker(background, new ApiListenProgressSink(api, errors), timeProvider);

            _playBack.StateChanged += OnPlayBackStateChanged;
            _playBack.Ended += OnPlayBackEnded;
            _remoteClock.Elapsed += OnRemoteClockElapsed;
            if (_remoteQueue.IsRemoteSession)
            {
                _remoteQueue.SnapshotChanged += OnRemoteSnapshotChanged;
                _remoteQueue.Error += OnRemoteQueueError;
                _remoteQueue.SessionReset += OnRemoteSessionReset;
                _remoteQueue.DevicesChanged += OnRemoteDevicesChanged;
                _remoteQueue.ConnectionChanged += OnRemoteConnectionChanged;
            }
        }

        public event Action? CommandsChanged;

        public event Action? RemoteSessionReset;

        public PlayBackDeviceDirectory Devices { get; }

        public BatchedObservableCollection<TrackViewModel> Queue => _queue.Tracks;

        public bool IsSignedIn => _session.CurrentUser != null;

        public bool IsPlayBackOwnedByThisDevice => !_remoteQueue.IsRemoteSession || _remoteQueue.OwnsPlayBack;

        public bool IsPlayingOnAnotherDevice
        {
            get
            {
                var activeDeviceId = ActiveDeviceId;

                return UsesRemoteQueue && activeDeviceId.HasValue && activeDeviceId != _remoteQueue.DeviceId;
            }
        }

        public bool CanSeek => HasCurrentTrack;

        public bool HasCurrentTrack => CurrentTrack != null;

        public bool CanTakeOver => IsPlayingOnAnotherDevice;

        public bool HasRemoteQueue => _remoteQueue.IsRemoteSession;

        public bool UsesRemoteQueue => _remoteQueue.IsRemoteSession && IsSignedIn;

        public TrackViewModel? CurrentTrack
        {
            get => _currentTrack;
            private set
            {
                if (SetProperty(ref _currentTrack, value))
                {
                    OnPropertyChanged(nameof(HasCurrentTrack));
                    OnPropertyChanged(nameof(CanSeek));
                    CommandsChanged?.Invoke();
                }
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PlayBackActionText))]
        public partial bool IsPlaying { get; private set; }

        public string PlayBackActionText => IsPlaying ? UiText.Pause : UiText.Play;

        [ObservableProperty]
        public partial bool IsShuffle { get; private set; }

        [ObservableProperty]
        public partial bool IsRepeat { get; private set; }

        [ObservableProperty]
        public partial bool? IsAutoplayEnabled { get; private set; }

        [ObservableProperty]
        public partial PlayBackContext? QueueContext { get; private set; }

        [ObservableProperty]
        public partial string? QueueContextTitle { get; private set; }

        public double PositionSeconds
        {
            get => _positionSeconds;
            private set
            {
                var previousText = PositionText;
                if (SetProperty(ref _positionSeconds, value) && PositionText != previousText)
                    OnPropertyChanged(nameof(PositionText));
            }
        }

        [ObservableProperty]
        public partial double SeekPositionSeconds { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DurationText))]
        public partial double DurationSeconds { get; private set; }

        public string PositionText => DurationFormatter.Clock(PositionSeconds);

        public string DurationText => DurationFormatter.Clock(DurationSeconds);

        public async Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            if (UsesRemoteQueue)
            {
                await StartRemotePlayBackAsync(
                    ResolveTrackContext(track),
                    new TrackPlayBackStart(track.Id),
                    cancellationToken);
                return;
            }

            if (!IsSignedIn)
            {
                ReplaceLocalQueue([track], startIndex: 0);
                await StartFromBeginningAsync(track, cancellationToken);
                return;
            }

            var source = _sources.Sources.FirstOrDefault(items => items.Any(item => ReferenceEquals(item, track)));
            var queue = (source?.Where(item => item.CanPlay) ?? [track]).ToList();
            var startIndex = queue.FindIndex(item => item.Id == track.Id);
            if (startIndex < 0)
            {
                queue.Add(track);
                startIndex = queue.Count - 1;
            }

            ReplaceLocalQueue(queue, startIndex);
            await StartFromBeginningAsync(track, cancellationToken);
        }

        PlayBackContext ResolveTrackContext(TrackViewModel track)
        {
            var context = _sources.FindContext(track);
            if (context != null)
                return context;

            var source = _sources.Sources.FirstOrDefault(items => items.Any(item => ReferenceEquals(item, track)));
            var trackIds = source?
                .Where(item => item.CanPlay)
                .Select(item => item.Id)
                .Distinct()
                .ToList() ?? [];

            return trackIds.Count > 1 && trackIds.Contains(track.Id)
                ? new SelectionPlayBackContext(trackIds)
                : new TrackPlayBackContext(track.Id);
        }

        public async Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken)
        {
            var playableTracks = tracks.Where(track => track.CanPlay).ToList();
            if (playableTracks.Count == 0)
                return;

            ReplaceLocalQueue(IsSignedIn ? playableTracks : [playableTracks[0]], startIndex: 0);
            await StartFromBeginningAsync(playableTracks[0], cancellationToken);
        }

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken)
        {
            if (!CanSeek || !double.IsFinite(positionSeconds))
                return Task.CompletedTask;

            var position = Math.Clamp(positionSeconds, 0, DurationSeconds);
            if (UsesRemoteQueue)
            {
                var entryId = CurrentRemoteEntryId;
                if (!entryId.HasValue)
                    return Task.CompletedTask;

                if (_remoteQueue.OwnsPlayBack)
                {
                    _seeks.RememberOwn(position);
                    SeekPlayBack(position);
                }
                else
                {
                    ShowRemoteSeek(position);
                }

                SyncRemoteOperation(new SeekPlayBackOperation(entryId.Value, position), "Sync remote seek");

                return Task.CompletedTask;
            }

            SeekPlayBack(position);
            return Task.CompletedTask;
        }

        public async Task TogglePlayBackAsync(CancellationToken cancellationToken)
        {
            var currentTrack = CurrentTrack;
            if (currentTrack == null)
                return;

            if (UsesRemoteQueue)
            {
                await ToggleRemotePlayBackAsync(currentTrack, cancellationToken);
                return;
            }

            if (IsPlaying)
                PauseEngine();
            else if (PositionSeconds > 0)
                _playBack.Resume();
            else
                await PlayTrackAsync(currentTrack, cancellationToken);
        }

        public async Task ToggleShuffleAsync(CancellationToken cancellationToken)
        {
            if (!UsesRemoteQueue)
            {
                IsShuffle = !IsShuffle;
                if (IsShuffle)
                    _queue.StartShuffle();

                return;
            }

            await RunRemoteOperationAsync(
                new SettingsPlayBackOperation([new ShufflePlayBackSetting(!IsShuffle)]),
                cancellationToken);
        }

        public async Task ToggleRepeatAsync(CancellationToken cancellationToken)
        {
            if (!UsesRemoteQueue)
            {
                IsRepeat = !IsRepeat;
                return;
            }

            var repeat = IsRepeat ? PlayBackRepeatMode.Off : PlayBackRepeatMode.Track;
            await RunRemoteOperationAsync(
                new SettingsPlayBackOperation([new RepeatPlayBackSetting(repeat)]),
                cancellationToken);
        }

        public Task ToggleAutoplayAsync(CancellationToken cancellationToken) => IsAutoplayEnabled.HasValue
            ? RunRemoteOperationAsync(
                new SettingsPlayBackOperation([new AutoplayPlayBackSetting(!IsAutoplayEnabled.Value)]),
                cancellationToken)
            : Task.CompletedTask;

        public async Task PlayPreviousAsync(CancellationToken cancellationToken)
        {
            if (Queue.Count == 0)
                return;

            if (UsesRemoteQueue)
            {
                await RunRemoteOperationAsync(
                    new PreviousPlayBackOperation(),
                    (snapshot, token) => StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token),
                    cancellationToken);
                return;
            }

            var previousTrack = _queue.MovePrevious(IsShuffle);
            if (previousTrack != null)
                await StartFromBeginningAsync(previousTrack, cancellationToken);
        }

        public async Task PlayNextAsync(CancellationToken cancellationToken)
        {
            if (Queue.Count == 0)
                return;

            if (UsesRemoteQueue)
            {
                var currentEntryId = CurrentRemoteEntryId;
                if (currentEntryId.HasValue)
                    await AdvanceRemoteQueueAsync(
                        new NextPlayBackOperation(currentEntryId.Value),
                        currentEntryId.Value,
                        cancellationToken);

                return;
            }

            var nextTrack = _queue.MoveNext(IsShuffle, IsRepeat);
            if (nextTrack == null)
                StopAndInterruptListening();
            else
                await StartFromBeginningAsync(nextTrack, cancellationToken);
        }

        public void OnIdentityChanged()
        {
            _remotePolling.Cancel();
            _start.Cancel();
        }

        public async Task ResetPrivateStateAsync(CancellationToken cancellationToken)
        {
            _remotePolling.Cancel();
            _remoteClock.Stop();
            await _listenTracker.ResetAsync(cancellationToken);

            _start.Cancel();
            StopPlayBack();

            IsShuffle = false;
            IsRepeat = false;
            ForgetQueueContext();
            CurrentTrack = null;
            _queue.Clear();
            CommandsChanged?.Invoke();
        }

        public Task FlushListenProgressAsync(CancellationToken cancellationToken) =>
            _listenTracker.FlushAsync(cancellationToken);

        public Task ResetListenTrackingAsync(CancellationToken cancellationToken) =>
            _listenTracker.ResetAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return;

            _start.Cancel();
            _playBack.StateChanged -= OnPlayBackStateChanged;
            _playBack.Ended -= OnPlayBackEnded;
            if (_remoteQueue.IsRemoteSession)
            {
                _remoteQueue.SnapshotChanged -= OnRemoteSnapshotChanged;
                _remoteQueue.Error -= OnRemoteQueueError;
                _remoteQueue.SessionReset -= OnRemoteSessionReset;
                _remoteQueue.DevicesChanged -= OnRemoteDevicesChanged;
                _remoteQueue.ConnectionChanged -= OnRemoteConnectionChanged;
            }

            _remoteClock.Elapsed -= OnRemoteClockElapsed;
            _remoteClock.Stop();
            await _remotePolling.StopAsync();
            StopPlayBack();
            try
            {
                await FlushListenProgressAsync(_background.ApplicationLifetime);
            }
            finally
            {
                _listenTracker.Dispose();
                _playBack.Dispose();
                if (_remoteQueue.IsRemoteSession)
                    await _remoteQueue.DisposeAsync();
            }
        }

        void SeekPlayBack(double positionSeconds)
        {
            _listenTracker.Interrupt();
            _seeks.Begin(positionSeconds, PositionSeconds);
            ShowPosition(positionSeconds);
            _playBack.Seek(positionSeconds);
        }

        void ShowPosition(double positionSeconds)
        {
            PositionSeconds = positionSeconds;
            SeekPositionSeconds = positionSeconds;
        }

        async Task StartTrackAsync(
            TrackViewModel track,
            double startPositionSeconds,
            CancellationToken cancellationToken)
        {
            if (!track.CanPlay || (UsesRemoteQueue && !_remoteQueue.OwnsPlayBack))
                return;

            var result = await _start.RunAsync(
                (lease, token) => PlayStreamAsync(track, startPositionSeconds, lease.UserId == null, token),
                TimeSpan.Zero,
                cancellationToken);
            if (result.Error != null)
                _errors.Report(result.Error);
        }

        async Task PlayStreamAsync(
            TrackViewModel track,
            double startPositionSeconds,
            bool isAnonymous,
            CancellationToken cancellationToken)
        {
            _preparedPlayBackEntryId = null;
            _playedEntryId = null;
            _errors.Clear();
            CurrentTrack = track;
            RequestListenFlush();
            StopPlayBack();

            var stream = await _streams.ResolveAsync(track.Id, isAnonymous, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            _previewDurationSeconds = stream.PreviewDurationSeconds;
            _listenTracker.Begin(stream.ListenId);
            await _playBack.PlayAsync(stream.Address, stream.PreviewDurationSeconds, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (startPositionSeconds > 0)
                SeekPlayBack(startPositionSeconds);

            _preparedPlayBackEntryId = track.QueueEntryId;
            _playedEntryId = IsPlaying ? track.QueueEntryId : null;
        }

        void OnPlayBackEnded()
        {
            if (UsesRemoteQueue && _preparedPlayBackEntryId != CurrentRemoteEntryId)
                return;

            _background.Run(HandlePlayBackEndedAsync, "Handle playback ended");
        }

        async Task HandlePlayBackEndedAsync(CancellationToken cancellationToken)
        {
            RequestListenFlush();

            if (!UsesRemoteQueue)
            {
                if (IsRepeat && CurrentTrack != null)
                {
                    await StartFromBeginningAsync(CurrentTrack, cancellationToken);
                    return;
                }

                await PlayNextAsync(cancellationToken);
                return;
            }

            var currentEntryId = CurrentRemoteEntryId;
            if (_remoteQueue.OwnsPlayBack && currentEntryId.HasValue)
                await AdvanceRemoteQueueAsync(
                    new EndedPlayBackOperation(currentEntryId.Value),
                    currentEntryId.Value,
                    cancellationToken);
        }

        async Task ToggleRemotePlayBackAsync(TrackViewModel currentTrack, CancellationToken cancellationToken)
        {
            var entryId = CurrentRemoteEntryId;
            if (!entryId.HasValue)
                return;

            var shouldPlay = !IsPlaying;
            if (shouldPlay && !HasReachableOwner)
            {
                await TakeOverPlayBackAsync(cancellationToken);
                if (!_remoteQueue.OwnsPlayBack)
                    return;
            }

            var setPlaying = new SetPlayingPlayBackOperation(entryId.Value, shouldPlay);
            if (_remoteQueue.OwnsPlayBack)
            {
                if (shouldPlay && _preparedPlayBackEntryId != entryId)
                {
                    await RunRemoteOperationAsync(
                        setPlaying,
                        (snapshot, token) => ResumeUnpreparedTrackAsync(currentTrack, snapshot, token),
                        cancellationToken);
                    return;
                }

                if (shouldPlay)
                    _playBack.Resume();
                else
                    PauseEngine();
            }

            SyncRemoteOperation(setPlaying, "Sync remote play state");
        }

        Task ResumeUnpreparedTrackAsync(
            TrackViewModel track,
            PlayBackSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            var position = snapshot.State.PositionSeconds;
            var isAtTheEnd = position >= Math.Max(0, track.Track.Duration - TrackEndToleranceSeconds);

            return StartTrackAsync(track, isAtTheEnd ? 0 : position, cancellationToken);
        }

        Task AdvanceRemoteQueueAsync(
            PlayBackOperation operation,
            Guid previousEntryId,
            CancellationToken cancellationToken) =>
            RunRemoteOperationAsync(
                operation,
                (snapshot, token) =>
                {
                    if (snapshot.State.CurrentEntryId != previousEntryId || snapshot.State.IsPlaying)
                        return StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);

                    _preparedPlayBackEntryId = null;
                    StopPlayBack();

                    return Task.CompletedTask;
                },
                cancellationToken);

        void PauseEngine()
        {
            _playBack.Pause();
            RequestListenFlush();
        }

        Task StartFromBeginningAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            StartTrackAsync(track, startPositionSeconds: 0, cancellationToken);

        void RequestListenFlush() => _background.Run(FlushListenProgressAsync, "Flush listen progress");

        void StopAndInterruptListening()
        {
            StopPlayBack();
            _listenTracker.Interrupt();
        }

        void ReplaceLocalQueue(IReadOnlyList<TrackViewModel> tracks, int startIndex)
        {
            _queue.Replace(tracks, startIndex);
            CommandsChanged?.Invoke();
        }

        double ResolveDurationSeconds(MediaPlayBackState state)
        {
            var catalogDurationSeconds = CurrentTrack?.Track.Duration ?? 0;
            if (catalogDurationSeconds <= 0)
                return state.DurationSeconds;

            if (_previewDurationSeconds > 0)
                return Math.Min(catalogDurationSeconds, _previewDurationSeconds);

            return catalogDurationSeconds;
        }

        void OnPlayBackStateChanged(MediaPlayBackState state)
        {
            if (UsesRemoteQueue && !_remoteQueue.OwnsPlayBack)
                return;

            IsPlaying = state.IsPlaying;
            DurationSeconds = ResolveDurationSeconds(state);
            if (!string.IsNullOrWhiteSpace(state.Error))
                _errors.ReportMessage(state.Error);

            if (string.IsNullOrWhiteSpace(state.Error) && _seeks.IsWaitingFor(state.PositionSeconds))
                return;

            _seeks.Complete();
            _listenTracker.Observe(state);
            ShowPosition(state.PositionSeconds);
            RequestCheckpoint(state);
        }

        void RequestCheckpoint(MediaPlayBackState state)
        {
            var entryId = CurrentRemoteEntryId;
            if (!UsesRemoteQueue
                || !_remoteQueue.OwnsPlayBack
                || !entryId.HasValue
                || _preparedPlayBackEntryId != entryId)
                return;

            var hasPlayed = _playedEntryId == entryId;
            _playedEntryId = state.IsPlaying ? entryId : null;

            if (!state.IsPlaying && !hasPlayed)
                return;

            if (state.IsPlaying && _timeProvider.GetUtcNow() - _lastRemoteCheckpoint < _remoteCheckpointInterval)
                return;

            _lastRemoteCheckpoint = _timeProvider.GetUtcNow();
            _background.Run(
                token => CheckpointRemotePlayBackAsync(entryId.Value, state, token),
                "Checkpoint remote playback");
        }

        void StopPlayBack()
        {
            _seeks.Complete();
            _playBack.Stop();
        }
    }
}
