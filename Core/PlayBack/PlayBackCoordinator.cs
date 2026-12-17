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
using Musify.Native.Core.PlayBack.Listening;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlayBackCoordinator : ObservableObject, IAsyncDisposable, ILibraryPlayBack
    {
        const double SeekEchoToleranceSeconds = 0.5;

        const double SeekConfirmationToleranceSeconds = 0.5;

        const int MaximumTrackedSeekTargets = 8;

        static readonly TimeSpan _seekConfirmationTimeout = TimeSpan.FromSeconds(3);

        static readonly TimeSpan _remoteCheckpointInterval = TimeSpan.FromSeconds(5);

        readonly IMusifyApi _api;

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

        readonly ShuffleOrder _shuffleOrder;

        readonly ListenTracker _listenTracker;

        readonly List<TrackViewModel> _queue = [];

        // Targets of seeks this device sent. The server echoes each one back in a snapshot, and that echo must not
        // seek the engine again, because by then the audio has already moved past the target.
        readonly List<double> _ownSeekTargets = [];

        int _queueIndex = -1;

        TrackViewModel? _currentTrack;

        bool _isPlaying;

        bool _isShuffle;

        bool _isRepeat;

        double _volume = 1;

        bool _isMuted;

        double _positionSeconds;

        double _seekPositionSeconds;

        PendingSeek? _pendingSeek;

        double _durationSeconds;

        int _playBackRequestId;

        int _disposeStarted;

        readonly Lock _playBackCancellationLock = new Lock();

        CancellationTokenSource? _playBackCancellation;

        CancellationTokenSource? _remotePollingCancellation;

        Task? _remotePollingTask;

        DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;

        long _appliedRemoteVersion = -1;

        long _lastRemotePositionRevision = -1;

        Guid? _lastRemoteEntryId;

        bool _lastRemoteIsPlaying;

        double _previewDurationSeconds;

        Guid? _preparedPlayBackEntryId;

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
            _api = api;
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
            _shuffleOrder = new ShuffleOrder(random);

            _listenTracker = new ListenTracker(background, new ApiListenProgressSink(api, errors), timeProvider);

            _playBack.StateChanged += OnPlayBackStateChanged;
            _playBack.Ended += OnPlayBackEnded;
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

        public BatchedObservableCollection<TrackViewModel> Queue { get; } = [];

        public IReadOnlyList<TrackViewModel> CurrentQueue => _queue;

        public bool IsSignedIn => _session.CurrentUser != null;

        public bool CanControlPlayBack => !_remoteQueue.IsRemoteSession || _remoteQueue.OwnsPlayBack || !IsSignedIn;

        public bool IsPlayBackOwnedByThisDevice => !_remoteQueue.IsRemoteSession || _remoteQueue.OwnsPlayBack;

        public bool IsPlayingOnAnotherDevice
        {
            get
            {
                var remoteQueue = _remoteQueue;
                var activeDeviceId = remoteQueue.Snapshot?.State.ActiveDeviceId;

                return IsSignedIn
                    && remoteQueue.IsRemoteSession
                    && activeDeviceId != null
                    && activeDeviceId != remoteQueue.DeviceId;
            }
        }

        public bool CanSeek => HasCurrentTrack && CanControlPlayBack;

        public bool HasCurrentTrack => CurrentTrack != null;

        public bool CanTakeOver => IsSignedIn && _remoteQueue.IsRemoteSession && IsPlayingOnAnotherDevice;

        public bool HasRemoteQueue => _remoteQueue.IsRemoteSession;

        // The shared queue of a signed-in account. Without it, playback runs on this device from a local queue.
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

        public bool IsPlaying
        {
            get => _isPlaying;
            private set
            {
                if (SetProperty(ref _isPlaying, value))
                    OnPropertyChanged(nameof(PlayBackActionText));
            }
        }

        public string PlayBackActionText => IsPlaying ? UiText.Pause : UiText.Play;

        public bool IsShuffle
        {
            get => _isShuffle;
            private set => SetProperty(ref _isShuffle, value);
        }

        public bool IsRepeat
        {
            get => _isRepeat;
            private set => SetProperty(ref _isRepeat, value);
        }

        public double Volume
        {
            get => _volume;
            set
            {
                if (!SetProperty(ref _volume, Math.Clamp(value, 0, 1)))
                    return;

                ApplyVolume();
                OnPropertyChanged(nameof(VolumeLevel));
            }
        }

        public bool IsMuted
        {
            get => _isMuted;
            private set
            {
                if (!SetProperty(ref _isMuted, value))
                    return;

                ApplyVolume();
                OnPropertyChanged(nameof(VolumeLevel));
            }
        }

        // Muting keeps the chosen volume. The slider shows silence while muted, and raising it unmutes, as on the web
        // player.
        public double VolumeLevel
        {
            get => IsMuted ? 0 : Volume;
            set
            {
                Volume = value;
                if (IsMuted && Volume > 0)
                    IsMuted = false;
            }
        }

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

        public double SeekPositionSeconds
        {
            get => _seekPositionSeconds;
            set => SetProperty(ref _seekPositionSeconds, value);
        }

        public double DurationSeconds
        {
            get => _durationSeconds;
            private set
            {
                if (SetProperty(ref _durationSeconds, value))
                    OnPropertyChanged(nameof(DurationText));
            }
        }

        public string PositionText => DurationFormatter.Clock(PositionSeconds);

        public string DurationText => DurationFormatter.Clock(DurationSeconds);

        public void ToggleMute() => IsMuted = !IsMuted;

        public async Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            if (UsesRemoteQueue)
            {
                await StartRemotePlayBackAsync(
                    new TrackPlayBackContext(track.Id),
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

        public async Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken)
        {
            var playableTracks = tracks.Where(track => track.CanPlay).ToList();
            if (playableTracks.Count == 0)
                return;

            // Without an account the queue holds one track, so there is nothing to go to next or back to.
            ReplaceLocalQueue(IsSignedIn ? playableTracks : [playableTracks[0]], startIndex: 0);
            await StartFromBeginningAsync(_queue[0], cancellationToken);
        }

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken)
        {
            if (!CanSeek || !double.IsFinite(positionSeconds))
                return Task.CompletedTask;

            var position = Math.Clamp(positionSeconds, 0, DurationSeconds);
            if (UsesRemoteQueue)
            {
                var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayBack || entryId == null)
                    return Task.CompletedTask;

                // This device plays the audio, so the engine moves first and the server learns about it afterwards.
                // Waiting for the round trip made every seek as slow as the network.
                RememberOwnSeek(position);
                SeekPlayBack(position);
                _background.Run(
                    token => ExecuteRemoteOperationAsync(new SeekPlayBackOperation(entryId.Value, position), token),
                    "Sync remote seek");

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
            if (!_remoteQueue.IsRemoteSession)
            {
                IsShuffle = !IsShuffle;
                if (IsShuffle)
                    _shuffleOrder.Rebuild(_queue.Count, _queueIndex);

                return;
            }

            if (!_remoteQueue.OwnsPlayBack)
                return;

            await _loading.RunAsync(async token =>
            {
                var change = new ShufflePlayBackSetting(!IsShuffle);
                await ExecuteRemoteOperationAsync(new SettingsPlayBackOperation([change]), token);
            }, cancellationToken);
        }

        public async Task ToggleRepeatAsync(CancellationToken cancellationToken)
        {
            if (!_remoteQueue.IsRemoteSession)
            {
                IsRepeat = !IsRepeat;
                return;
            }

            if (!_remoteQueue.OwnsPlayBack)
                return;

            await _loading.RunAsync(async token =>
            {
                var change = new RepeatPlayBackSetting(IsRepeat ? PlayBackRepeatMode.Off : PlayBackRepeatMode.Track);
                await ExecuteRemoteOperationAsync(new SettingsPlayBackOperation([change]), token);
            }, cancellationToken);
        }

        // The queue decides whether there is somewhere to go, not the account: without an account the queue holds
        // one track, so these do nothing there.
        public async Task PlayPreviousAsync(CancellationToken cancellationToken)
        {
            if (_queue.Count == 0)
                return;

            if (UsesRemoteQueue)
            {
                if (!_remoteQueue.OwnsPlayBack)
                    return;

                await _loading.RunAsync(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(new PreviousPlayBackOperation(), token))
                        return;

                    await StartRemoteSnapshotCurrentAsync(_remoteQueue.Snapshot, startAtBeginning: true, token);
                }, cancellationToken);
                return;
            }

            // At the start of the queue, or of the shuffled order, the current track starts over.
            _queueIndex = IsShuffle
                ? _shuffleOrder.MovePrevious() ?? _queueIndex
                : Math.Max(0, _queueIndex - 1);
            await StartFromBeginningAsync(_queue[_queueIndex], cancellationToken);
        }

        public async Task PlayNextAsync(CancellationToken cancellationToken)
        {
            if (_queue.Count == 0)
                return;

            if (UsesRemoteQueue)
            {
                var currentEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayBack || currentEntryId == null)
                    return;

                await _loading.RunAsync(
                    token => AdvanceRemoteQueueAsync(new NextPlayBackOperation(currentEntryId.Value), currentEntryId, token),
                    cancellationToken);
                return;
            }

            var nextIndex = FindNextLocalIndex();
            if (nextIndex == null)
            {
                StopAndInterruptListening();
                return;
            }

            _queueIndex = nextIndex.Value;
            await StartFromBeginningAsync(_queue[_queueIndex], cancellationToken);
        }

        public void OnIdentityChanged()
        {
            _pendingSeek = null;
            _remotePollingCancellation?.Cancel();
            CancelCurrentPlayBack();
            Interlocked.Increment(ref _playBackRequestId);
        }

        public async Task ResetPrivateStateAsync(CancellationToken cancellationToken)
        {
            _remotePollingCancellation?.Cancel();
            await _listenTracker.ResetAsync(cancellationToken);

            CancelCurrentPlayBack();
            StopPlayBack();
            Interlocked.Increment(ref _playBackRequestId);

            IsShuffle = false;
            IsRepeat = false;
            CurrentTrack = null;
            _queue.Clear();
            Queue.Clear();
            CommandsChanged?.Invoke();
        }

        public Task FlushListenProgressAsync(CancellationToken cancellationToken) =>
            _listenTracker.FlushAsync(cancellationToken);

        public Task ResetListenTrackingAsync(CancellationToken cancellationToken) =>
            _listenTracker.ResetAsync(cancellationToken);

        // The container tracks the coordinator once per registration (itself and as ILibraryPlayback), so a second call
        // must do nothing.
        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposeStarted, 1) == 1)
                return;

            Interlocked.Increment(ref _playBackRequestId);
            CancelCurrentPlayBack();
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

            var pollingCancellation = _remotePollingCancellation;
            pollingCancellation?.Cancel();
            var pollingTask = _remotePollingTask;
            if (pollingTask != null)
            {
                try
                {
                    await pollingTask;
                }
                catch (OperationCanceledException) when (pollingCancellation?.IsCancellationRequested == true)
                {
                    // Expected: polling was cancelled above, and this wait only lets it finish.
                    _logger.LogDebug("Remote queue polling stopped for disposal.");
                }
            }

            _remotePollingCancellation?.Dispose();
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
            _pendingSeek = new PendingSeek(positionSeconds, PositionSeconds, _timeProvider.GetTimestamp());
            PositionSeconds = positionSeconds;
            SeekPositionSeconds = positionSeconds;
            _playBack.Seek(positionSeconds);
        }

        void RememberOwnSeek(double positionSeconds)
        {
            _ownSeekTargets.Add(positionSeconds);
            if (_ownSeekTargets.Count > MaximumTrackedSeekTargets)
                _ownSeekTargets.RemoveAt(0);
        }

        void ApplyVolume() => _playBack.SetVolume(IsMuted ? 0 : _volume);

        async Task StartTrackAsync(
            TrackViewModel track,
            double startPositionSeconds,
            bool shouldPlay,
            CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            if (UsesRemoteQueue && !_remoteQueue.OwnsPlayBack)
                return;

            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);

            _preparedPlayBackEntryId = null;
            var requestId = Interlocked.Increment(ref _playBackRequestId);
            var requestCancellation = BeginPlayBackRequest(lease.Token);
            _errors.Clear();
            CurrentTrack = track;
            try
            {
                // The previous track's progress is submitted even when this start is superseded or cancelled.
                await FlushListenProgressAsync(_background.ApplicationLifetime);
                if (requestId != Volatile.Read(ref _playBackRequestId))
                    return;

                StopPlayBack();
                var anonymousLimitSeconds = 0;
                if (lease.UserId == null)
                {
                    var config = await _api.Listening.GetPlayBackConfigAsync(requestCancellation.Token);
                    lease.ThrowIfStale();
                    requestCancellation.Token.ThrowIfCancellationRequested();
                    if (!config.AllowAnonymousListening)
                        throw new UserMessageException(UiText.SignInToListen);
                    if (config.AnonymousFragmentSeconds <= 0)
                        throw new InvalidDataException("The Musify API returned an invalid anonymous playback limit.");

                    anonymousLimitSeconds = config.AnonymousFragmentSeconds;
                }

                var stream = await _api.Tracks.GetTrackStreamAsync(track.Id, requestCancellation.Token);
                lease.ThrowIfStale();
                if (requestId != Volatile.Read(ref _playBackRequestId))
                    return;

                var uri = BuildStreamUri(stream);
                _previewDurationSeconds = lease.UserId == null
                    ? Math.Min(stream.PreviewDurationSeconds ?? anonymousLimitSeconds, anonymousLimitSeconds)
                    : stream.PreviewDurationSeconds ?? 0;
                _listenTracker.Begin(stream.ListenId);
                await _playBack.PlayAsync(uri, _previewDurationSeconds, requestCancellation.Token);
                lease.ThrowIfStale();

                if (startPositionSeconds > 0)
                    SeekPlayBack(startPositionSeconds);

                if (!shouldPlay)
                    _playBack.Pause();

                _preparedPlayBackEntryId = track.QueueEntryId;
            }
            catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested)
            {
                // A newer request or an account change cancelled this start, so there is no failure to report.
                _logger.LogDebug("Playback start for track {TrackId} was cancelled.", track.Id);
            }
            catch (Exception exception)
            {
                if (requestId == Volatile.Read(ref _playBackRequestId))
                {
                    _logger.LogDebug("Playback failed to start for track {TrackId}.", track.Id);
                    _preparedPlayBackEntryId = null;
                    _errors.Report(exception);
                }
            }
            finally
            {
                EndPlayBackRequest(requestCancellation);
            }
        }

        void OnPlayBackEnded()
        {
            _background.Run(HandlePlayBackEndedAsync, "Handle playback ended");
        }

        async Task HandlePlayBackEndedAsync(CancellationToken cancellationToken)
        {
            await FlushListenProgressAsync(cancellationToken);

            if (!UsesRemoteQueue)
            {
                await PlayNextAsync(cancellationToken);
                return;
            }

            var currentEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
            if (!_remoteQueue.OwnsPlayBack || currentEntryId == null)
                return;

            await AdvanceRemoteQueueAsync(new EndedPlayBackOperation(currentEntryId.Value), currentEntryId, cancellationToken);
        }

        async Task ToggleRemotePlayBackAsync(TrackViewModel currentTrack, CancellationToken cancellationToken)
        {
            var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
            if (!_remoteQueue.OwnsPlayBack || entryId == null)
                return;

            var shouldPlay = !IsPlaying;
            if (shouldPlay && _preparedPlayBackEntryId != entryId)
            {
                await _loading.RunAsync(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(
                            new SetPlayingPlayBackOperation(entryId.Value, shouldPlay),
                            token))
                        return;

                    var resumePosition = _remoteQueue.Snapshot?.State.PositionSeconds ?? PositionSeconds;
                    if (resumePosition >= Math.Max(0, currentTrack.Track.Duration - 0.25))
                        resumePosition = 0;

                    await StartTrackAsync(currentTrack, resumePosition, shouldPlay: true, cancellationToken: token);
                }, cancellationToken);

                return;
            }

            // The audio is already loaded here, so the engine answers the click right away and the server is told
            // afterwards. Awaiting the round trip first delayed every pause and made repeated clicks get dropped
            // while the command was still running.
            if (shouldPlay)
                _playBack.Resume();
            else
                PauseEngine();

            _background.Run(
                token => ExecuteRemoteOperationAsync(new SetPlayingPlayBackOperation(entryId.Value, shouldPlay), token),
                "Sync remote play state");
        }

        // The server decides what follows the entry that ended or was skipped. Without a successor it stops playing.
        async Task AdvanceRemoteQueueAsync(
            PlayBackOperation operation,
            Guid? previousEntryId,
            CancellationToken cancellationToken)
        {
            if (!await ExecuteRemoteOperationAsync(operation, cancellationToken))
                return;

            var snapshot = _remoteQueue.Snapshot;
            if (snapshot != null && snapshot.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
            {
                _preparedPlayBackEntryId = null;
                StopPlayBack();
                return;
            }

            await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, cancellationToken);
        }

        void PauseEngine()
        {
            _playBack.Pause();
            _background.Run(FlushListenProgressAsync, "Flush listen progress");
        }

        Task StartFromBeginningAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            StartTrackAsync(track, startPositionSeconds: 0, shouldPlay: true, cancellationToken: cancellationToken);

        void StopAndInterruptListening()
        {
            StopPlayBack();
            _listenTracker.Interrupt();
        }

        void ReplaceLocalQueue(IReadOnlyCollection<TrackViewModel> tracks, int startIndex)
        {
            _queue.Clear();
            _queue.AddRange(tracks);
            _queueIndex = startIndex;
            _shuffleOrder.Rebuild(_queue.Count, _queueIndex);
            Queue.ReplaceAll(_queue);
            CommandsChanged?.Invoke();
        }

        // Repeating the queue wraps to its start. A shuffled queue walks its own order instead.
        int? FindNextLocalIndex()
        {
            if (IsShuffle)
                return _shuffleOrder.MoveNext(IsRepeat);

            if (_queueIndex < _queue.Count - 1)
                return _queueIndex + 1;

            return IsRepeat ? 0 : null;
        }

        // The engine's length estimate moves while a stream is probed, which made the total flip between two seconds.
        // The catalog duration does not move, so it wins unless a preview shortens what can be played.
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
            IsPlaying = state.IsPlaying;
            DurationSeconds = ResolveDurationSeconds(state);
            if (!string.IsNullOrWhiteSpace(state.Error))
                _errors.ReportMessage(state.Error);

            // A seek can return while the engine still reports the old position.
            var pending = _pendingSeek;
            if (pending != null && string.IsNullOrWhiteSpace(state.Error)
                && _timeProvider.GetElapsedTime(pending.RequestedAt) < _seekConfirmationTimeout
                && (Math.Abs(state.PositionSeconds - pending.TargetSeconds) > SeekConfirmationToleranceSeconds
                    || (state.PositionSeconds == pending.PreviousPositionSeconds
                        && state.PositionSeconds != pending.TargetSeconds)))
                return;

            _pendingSeek = null;
            _listenTracker.Observe(state);
            PositionSeconds = state.PositionSeconds;
            SeekPositionSeconds = state.PositionSeconds;

            var remoteQueue = _remoteQueue;
            var currentEntryId = remoteQueue.Snapshot?.State.CurrentEntryId;

            if (remoteQueue.IsRemoteSession
                && remoteQueue.OwnsPlayBack
                && IsSignedIn
                && currentEntryId != null
                && (!state.IsPlaying || _timeProvider.GetUtcNow() - _lastRemoteCheckpoint >= _remoteCheckpointInterval))
            {
                _lastRemoteCheckpoint = _timeProvider.GetUtcNow();
                _background.Run(
                    token => CheckpointRemotePlayBackAsync(remoteQueue, currentEntryId.Value, state, token),
                    "Checkpoint remote playback");
            }
        }

        void StopPlayBack()
        {
            _pendingSeek = null;
            _playBack.Stop();
        }

        // The source in the field is never disposed: a request removes itself from the field before it disposes the
        // source, and both steps, like every cancel, happen under the lock.
        CancellationTokenSource BeginPlayBackRequest(CancellationToken parentToken)
        {
            var request = CancellationTokenSource.CreateLinkedTokenSource(parentToken);
            lock (_playBackCancellationLock)
            {
                _playBackCancellation?.Cancel();
                _playBackCancellation = request;
            }

            return request;
        }

        void EndPlayBackRequest(CancellationTokenSource request)
        {
            lock (_playBackCancellationLock)
            {
                if (ReferenceEquals(_playBackCancellation, request))
                    _playBackCancellation = null;

                request.Dispose();
            }
        }

        void CancelCurrentPlayBack()
        {
            lock (_playBackCancellationLock)
            {
                _playBackCancellation?.Cancel();
                _playBackCancellation = null;
            }
        }

        static Uri BuildStreamUri(TrackStream stream)
        {
            var builder = new UriBuilder(stream.ManifestUrl);
            var query = builder.Query.TrimStart('?');
            builder.Query = string.IsNullOrEmpty(query)
                ? $"t={Uri.EscapeDataString(stream.Ticket)}"
                : $"{query}&t={Uri.EscapeDataString(stream.Ticket)}";
            return builder.Uri;
        }

        sealed record PendingSeek(double TargetSeconds, double PreviousPositionSeconds, long RequestedAt);
    }
}
