using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed partial class PlaybackCoordinator : ObservableObject, IAsyncDisposable
    {
        readonly IMusifyApi _api;

        const double SeekEchoToleranceSeconds = 0.5;

        const double SeekConfirmationToleranceSeconds = 0.5;

        const int MaximumTrackedSeekTargets = 8;

        static readonly TimeSpan _inputTraceWindow = TimeSpan.FromSeconds(2);

        static readonly TimeSpan _seekConfirmationTimeout = TimeSpan.FromSeconds(3);

        sealed record PendingSeek(double TargetSeconds, double PreviousPositionSeconds, long RequestedAt);

        readonly IMediaPlayback _playback;

        readonly SessionState _session;

        readonly IRemoteQueue _remoteQueue;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoading;

        readonly Action<Exception> _setError;

        readonly Action _clearError;

        readonly Action<string> _setErrorMessage;

        readonly Func<IEnumerable<IEnumerable<TrackViewModel>>> _playbackSources;

        readonly Func<PlaybackQueueEntry, PlaybackTrack, TrackViewModel> _createQueueTrack;

        readonly Action _remoteSessionReset;

        readonly ListenTracker _listenTracker;

        readonly List<TrackViewModel> _queue = [];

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

        int _playbackRequestId;

        CancellationTokenSource? _playbackCancellation;

        CancellationTokenSource? _remotePollingCancellation;

        Task? _remotePollingTask;

        readonly TimeProvider _timeProvider;

        readonly ILogger<PlaybackCoordinator> _logger;

        DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;

        long _appliedRemoteVersion = -1;

        long _lastRemotePositionRevision = -1;

        Guid? _lastRemoteEntryId;

        bool _lastRemoteIsPlaying;

        double _previewDurationSeconds;

        // Targets of seeks this device sent. The server echoes each one back in a snapshot, and that echo must not
        // seek the engine again, because by then the audio has already moved past the target.
        readonly List<double> _ownSeekTargets = [];

        Guid? _preparedPlaybackEntryId;

        PendingToggle? _pendingToggle;

        ButtonInput? _lastButtonInput;

        public PlaybackCoordinator(
            IMusifyApi api,
            IMediaPlayback playback,
            SessionState session,
            IRemoteQueue remoteQueue,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            Func<Func<CancellationToken, Task>, CancellationToken, Task> runLoading,
            Action<Exception> setError,
            Action clearError,
            Action<string> setErrorMessage,
            Func<IEnumerable<IEnumerable<TrackViewModel>>> playbackSources,
            Func<PlaybackQueueEntry, PlaybackTrack, TrackViewModel> createQueueTrack,
            Action remoteSessionReset,
            TimeProvider timeProvider,
            ILogger<PlaybackCoordinator> logger)
        {
            _api = api;
            _timeProvider = timeProvider;
            _logger = logger;
            _playback = playback;
            _session = session;
            _remoteQueue = remoteQueue;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _runLoading = runLoading;
            _setError = setError;
            _clearError = clearError;
            _setErrorMessage = setErrorMessage;
            _playbackSources = playbackSources;
            _createQueueTrack = createQueueTrack;
            _remoteSessionReset = remoteSessionReset;

            _listenTracker = new ListenTracker(
                background,
                (listenId, seconds) => api.Listening.RecordListeningProgressAsync(
                    listenId,
                    seconds,
                    cancellationToken: background.ApplicationLifetime),
                exception => setError(exception),
                elapsedSeconds: null);

            _playback.StateChanged += OnPlaybackStateChanged;
            _playback.Ended += OnPlaybackEnded;
            if (_remoteQueue.IsRemoteSession)
            {
                _remoteQueue.SnapshotChanged += OnRemoteSnapshotChanged;
                _remoteQueue.Error += OnRemoteQueueError;
                _remoteQueue.SessionReset += OnRemoteSessionReset;
                _remoteQueue.DevicesChanged += OnRemoteDevicesChanged;
            }
        }

        public event Action? CommandsChanged;

        public BatchedObservableCollection<TrackViewModel> Queue { get; } = [];

        public IReadOnlyList<TrackViewModel> CurrentQueue => _queue;

        public bool IsSignedIn => _session.CurrentUser != null;

        internal bool CanControlPlayback => !_remoteQueue.IsRemoteSession || _remoteQueue.OwnsPlayback || !IsSignedIn;

        public bool IsPlaybackOwnedByThisDevice => !_remoteQueue.IsRemoteSession || _remoteQueue.OwnsPlayback;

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

        public bool CanSeek => HasCurrentTrack && CanControlPlayback;

        public bool HasCurrentTrack => CurrentTrack != null;

        public bool CanTakeOver => IsSignedIn && _remoteQueue.IsRemoteSession && IsPlayingOnAnotherDevice;

        public bool HasRemoteQueue => _remoteQueue.IsRemoteSession;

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
                    OnPropertyChanged(nameof(PlaybackActionText));
            }
        }

        public string PlaybackActionText => IsPlaying ? "Pause" : "Play";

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

        public void ToggleMute() => IsMuted = !IsMuted;

        void ApplyVolume() => _playback.SetVolume(IsMuted ? 0 : _volume);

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

        public string PositionText => FormatTime(PositionSeconds);

        public string DurationText => FormatTime(DurationSeconds);

        public async Task PlayTrackAsync(TrackViewModel track)
        {
            if (!track.CanPlay)
                return;

            if (_remoteQueue.IsRemoteSession && IsSignedIn)
            {
                await StartRemotePlaybackAsync(new TrackPlaybackContext(track.Id), new TrackPlaybackStart(track.Id));
                return;
            }

            _queue.Clear();
            if (!IsSignedIn)
            {
                _queue.Add(track);
                _queueIndex = 0;
                ReplaceQueue();
                await StartTrackAsync(
                    track,
                    startPositionSeconds: 0,
                    shouldPlay: true,
                    cancellationToken: _background.ApplicationLifetime);
                return;
            }

            var source = _playbackSources().FirstOrDefault(items => items.Any(item => ReferenceEquals(item, track)));
            var playableSource = source?.Where(item => item.CanPlay);
            _queue.AddRange(playableSource ?? [track]);
            _queueIndex = _queue.FindIndex(item => item.Id == track.Id);
            if (_queueIndex < 0)
            {
                _queue.Add(track);
                _queueIndex = _queue.Count - 1;
            }

            ReplaceQueue();
            await StartTrackAsync(
                track,
                startPositionSeconds: 0,
                shouldPlay: true,
                cancellationToken: _background.ApplicationLifetime);
        }

        public async Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks)
        {
            var playableTracks = tracks.Where(track => track.CanPlay).ToList();
            if (playableTracks.Count == 0)
                return;

            _queue.Clear();
            if (IsSignedIn)
                _queue.AddRange(playableTracks);
            else
                _queue.Add(playableTracks[0]);

            _queueIndex = 0;
            ReplaceQueue();
            await StartTrackAsync(
                _queue[0],
                startPositionSeconds: 0,
                shouldPlay: true,
                cancellationToken: _background.ApplicationLifetime);
        }

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken)
        {
            if (!CanSeek || !double.IsFinite(positionSeconds))
                return Task.CompletedTask;

            var position = Math.Clamp(positionSeconds, 0, DurationSeconds);
            if (_remoteQueue.IsRemoteSession && IsSignedIn)
            {
                var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || entryId == null)
                    return Task.CompletedTask;

                // This device plays the audio, so the engine moves first and the server learns about it afterwards.
                // Waiting for the round trip made every seek as slow as the network.
                RememberOwnSeek(position);
                SeekPlayback(position);
                _background.Run(
                    token => ExecuteRemoteOperationAsync(new SeekPlaybackOperation(entryId.Value, position), token),
                    "Sync remote seek");

                return Task.CompletedTask;
            }

            SeekPlayback(position);
            return Task.CompletedTask;
        }

        void SeekPlayback(double positionSeconds)
        {
            _listenTracker.Interrupt();
            _pendingSeek = new PendingSeek(positionSeconds, PositionSeconds, _timeProvider.GetTimestamp());
            PositionSeconds = positionSeconds;
            SeekPositionSeconds = positionSeconds;
            _playback.Seek(positionSeconds);
        }

        void RememberOwnSeek(double positionSeconds)
        {
            _ownSeekTargets.Add(positionSeconds);
            if (_ownSeekTargets.Count > MaximumTrackedSeekTargets)
                _ownSeekTargets.RemoveAt(0);
        }

        public async Task TogglePlaybackAsync()
        {
            var requestedAt = _timeProvider.GetTimestamp();
            var currentTrack = CurrentTrack;
            if (currentTrack == null)
                return;

            if (_remoteQueue.IsRemoteSession && IsSignedIn)
            {
                var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || entryId == null)
                    return;

                var shouldPlay = !IsPlaying;
                if (shouldPlay && _preparedPlaybackEntryId != entryId)
                {
                    await RunLoadingAsync(async token =>
                    {
                        if (!await ExecuteRemoteOperationAsync(
                                new SetPlayingPlaybackOperation(entryId.Value, shouldPlay),
                                token))
                            return;

                        var resumePosition = _remoteQueue.Snapshot?.State.PositionSeconds ?? PositionSeconds;
                        if (resumePosition >= Math.Max(0, currentTrack.Track.Duration - 0.25))
                            resumePosition = 0;

                        await StartTrackAsync(currentTrack, resumePosition, shouldPlay: true, cancellationToken: token);
                    }, cancellationToken: _background.ApplicationLifetime);

                    return;
                }

                // The audio is already loaded here, so the engine answers the click right away and the server is told
                // afterwards. Awaiting the round trip first delayed every pause and made repeated clicks get dropped
                // while the command was still running.
                if (shouldPlay)
                {
                    TraceEngineCommand("Resume", requestedAt, expectedIsPlaying: true);
                    _playback.Resume();
                }
                else
                {
                    TraceEngineCommand("Pause", requestedAt, expectedIsPlaying: false);
                    _playback.Pause();
                    _background.Run(_ => FlushListenProgressAsync(), "Flush listen progress");
                }

                _background.Run(
                    token => ExecuteRemoteOperationAsync(new SetPlayingPlaybackOperation(entryId.Value, shouldPlay), token),
                    "Sync remote play state");

                return;
            }

            if (IsPlaying)
            {
                TraceEngineCommand("Pause", requestedAt, expectedIsPlaying: false);
                _playback.Pause();
                _background.Run(_ => FlushListenProgressAsync(), "Flush listen progress");
            }
            else if (PositionSeconds > 0)
            {
                TraceEngineCommand("Resume", requestedAt, expectedIsPlaying: true);
                _playback.Resume();
            }
            else
                await PlayTrackAsync(currentTrack);
        }

        public async Task ToggleShuffleAsync()
        {
            if (!_remoteQueue.IsRemoteSession)
            {
                IsShuffle = !IsShuffle;
                return;
            }

            if (!_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                var change = new ShufflePlaybackSetting(!IsShuffle);
                await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
            }, _background.ApplicationLifetime);
        }

        public async Task ToggleRepeatAsync()
        {
            if (!_remoteQueue.IsRemoteSession)
            {
                IsRepeat = !IsRepeat;
                return;
            }

            if (!_remoteQueue.OwnsPlayback)
                return;

            await RunLoadingAsync(async token =>
            {
                var change = new RepeatPlaybackSetting(IsRepeat ? PlaybackRepeatMode.Off : PlaybackRepeatMode.Track);
                await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
            }, _background.ApplicationLifetime);
        }

        public async Task PlayPreviousAsync()
        {
            if (!IsSignedIn || _queue.Count == 0)
                return;

            if (_remoteQueue.IsRemoteSession)
            {
                if (!_remoteQueue.OwnsPlayback)
                    return;

                await RunLoadingAsync(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(new PreviousPlaybackOperation(), token))
                        return;

                    await StartRemoteSnapshotCurrentAsync(_remoteQueue.Snapshot, startAtBeginning: true, token);
                }, _background.ApplicationLifetime);
                return;
            }

            _queueIndex = Math.Max(0, _queueIndex - 1);
            await StartTrackAsync(
                _queue[_queueIndex],
                startPositionSeconds: 0,
                shouldPlay: true,
                cancellationToken: _background.ApplicationLifetime);
        }

        public async Task PlayNextAsync()
        {
            if (!IsSignedIn || _queue.Count == 0)
                return;

            if (_remoteQueue.IsRemoteSession)
            {
                var currentEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || currentEntryId == null)
                    return;

                await RunLoadingAsync(async token =>
                {
                    var previousEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                    if (!await ExecuteRemoteOperationAsync(new NextPlaybackOperation(currentEntryId.Value), token))
                        return;

                    var snapshot = _remoteQueue.Snapshot;
                    if (snapshot != null
                        && snapshot.State.CurrentEntryId == previousEntryId
                        && !snapshot.State.IsPlaying)
                    {
                        _preparedPlaybackEntryId = null;
                        StopPlayback();
                        return;
                    }

                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
                }, _background.ApplicationLifetime);
                return;
            }

            if (_queueIndex >= _queue.Count - 1 && !IsRepeat)
            {
                StopPlayback();
                _listenTracker.Interrupt();
                return;
            }

            if (IsShuffle && _queue.Count > 1)
            {
                var candidates = Enumerable.Range(0, _queue.Count).Where(index => index != _queueIndex).ToArray();
                _queueIndex = candidates[Random.Shared.Next(candidates.Length)];
            }
            else
            {
                _queueIndex = (_queueIndex + 1) % _queue.Count;
            }

            await StartTrackAsync(
                _queue[_queueIndex],
                startPositionSeconds: 0,
                shouldPlay: true,
                cancellationToken: _background.ApplicationLifetime);
        }

        public void OnIdentityChanged()
        {
            _pendingSeek = null;
            _remotePollingCancellation?.Cancel();
            CancelCurrentPlayback();
            Interlocked.Increment(ref _playbackRequestId);
        }

        public async Task ResetPrivateStateAsync()
        {
            _remotePollingCancellation?.Cancel();
            await _listenTracker.ResetAsync();

            CancelCurrentPlayback();
            StopPlayback();
            Interlocked.Increment(ref _playbackRequestId);

            IsShuffle = false;
            IsRepeat = false;
            CurrentTrack = null;
            _queue.Clear();
            Queue.Clear();
            CommandsChanged?.Invoke();
        }

        public Task FlushListenProgressAsync() => _listenTracker.FlushAsync();

        public Task ResetListenTrackingAsync() => _listenTracker.ResetAsync();

        public async ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _playbackRequestId);
            CancelCurrentPlayback();
            _playback.StateChanged -= OnPlaybackStateChanged;
            _playback.Ended -= OnPlaybackEnded;
            if (_remoteQueue.IsRemoteSession)
            {
                _remoteQueue.SnapshotChanged -= OnRemoteSnapshotChanged;
                _remoteQueue.Error -= OnRemoteQueueError;
                _remoteQueue.SessionReset -= OnRemoteSessionReset;
                _remoteQueue.DevicesChanged -= OnRemoteDevicesChanged;
            }

            _remotePollingCancellation?.Cancel();
            var pollingTask = _remotePollingTask;
            if (pollingTask != null)
            {
                try
                {
                    await pollingTask;
                }
                catch (OperationCanceledException)
                {
                }
            }

            _remotePollingCancellation?.Dispose();
            StopPlayback();
            try
            {
                await FlushListenProgressAsync();
            }
            finally
            {
                _listenTracker.Dispose();
                _playback.Dispose();
                if (_remoteQueue.IsRemoteSession)
                    await _remoteQueue.DisposeAsync();
            }
        }

        async Task StartTrackAsync(
            TrackViewModel track,
            double startPositionSeconds,
            bool shouldPlay,
            CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            if (_remoteQueue.IsRemoteSession && IsSignedIn && !_remoteQueue.OwnsPlayback)
                return;

            using var lease = _session.Capture(requireSignedIn: false, cancellationToken);

            _preparedPlaybackEntryId = null;
            var requestId = Interlocked.Increment(ref _playbackRequestId);
            var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            var previousCancellation = Interlocked.Exchange(ref _playbackCancellation, requestCancellation);
            CancelPlaybackSource(previousCancellation);
            _clearError();
            CurrentTrack = track;
            try
            {
                await FlushListenProgressAsync();
                if (requestId != Volatile.Read(ref _playbackRequestId))
                    return;

                StopPlayback();
                var anonymousLimitSeconds = 0;
                if (lease.UserId == null)
                {
                    var config = await _api.Listening.GetPlaybackConfigAsync(requestCancellation.Token);
                    lease.ThrowIfStale();
                    requestCancellation.Token.ThrowIfCancellationRequested();
                    if (!config.AllowAnonymousListening)
                        throw new InvalidOperationException(UiText.SignInToListen);
                    if (config.AnonymousFragmentSeconds <= 0)
                        throw new InvalidDataException("The Musify API returned an invalid anonymous playback limit.");

                    anonymousLimitSeconds = config.AnonymousFragmentSeconds;
                }

                var stream = await _api.Tracks.GetTrackStreamAsync(track.Id, requestCancellation.Token);
                lease.ThrowIfStale();
                if (requestId != Volatile.Read(ref _playbackRequestId))
                    return;

                var uri = BuildStreamUri(stream);
                _previewDurationSeconds = lease.UserId == null
                    ? Math.Min(stream.PreviewDurationSeconds ?? anonymousLimitSeconds, anonymousLimitSeconds)
                    : stream.PreviewDurationSeconds ?? 0;
                _listenTracker.Begin(stream.ListenId);
                await _playback.PlayAsync(uri, _previewDurationSeconds, requestCancellation.Token);
                lease.ThrowIfStale();

                if (startPositionSeconds > 0)
                    SeekPlayback(startPositionSeconds);

                if (!shouldPlay)
                    _playback.Pause();

                _preparedPlaybackEntryId = track.QueueEntryId;
            }
            catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                if (requestId == Volatile.Read(ref _playbackRequestId))
                {
                    _logger.LogError(exception, "Playback failed to start for track {TrackId}.", track.Id);
                    _preparedPlaybackEntryId = null;
                    _setError(exception);
                }
            }
            finally
            {
                Interlocked.CompareExchange(ref _playbackCancellation, null, requestCancellation);
                requestCancellation.Dispose();
            }
        }

        void OnPlaybackEnded()
        {
            _background.Run(HandlePlaybackEndedAsync, "Handle playback ended");
        }

        async Task HandlePlaybackEndedAsync(CancellationToken cancellationToken)
        {
            await FlushListenProgressAsync();
            if (!IsSignedIn)
            {
                StopPlayback();
                _listenTracker.Interrupt();
                return;
            }

            if (_remoteQueue.IsRemoteSession)
            {
                var currentEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || currentEntryId == null)
                    return;

                var previousEntryId = currentEntryId.Value;
                if (!await ExecuteRemoteOperationAsync(
                        new EndedPlaybackOperation(previousEntryId),
                        cancellationToken))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot?.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
                {
                    _preparedPlaybackEntryId = null;
                    StopPlayback();
                    return;
                }

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, cancellationToken);
                return;
            }

            await PlayNextAsync();
        }

        // Latency trace for the pause and resume buttons. It covers the software path only: from the OS input event to
        // VLC's state flag. It cannot see the sound itself, which keeps playing until the audio output buffer drains.
        // Every line carries the wall-clock time at which the event happened, so a line that shows up late in the log
        // can be told apart from an event that really was late.
        public void TraceButtonInput(string button, TimeSpan inputQueueDelay)
        {
            if (!_logger.IsEnabled(LogLevel.Debug))
                return;

            var receivedAt = _timeProvider.GetTimestamp();
            _lastButtonInput = new ButtonInput(button, receivedAt, inputQueueDelay);
            _logger.LogDebug(
                "Playback trace [{EventTime}]: {Button} released, the OS held the input {InputQueueMilliseconds:0} ms " +
                "before the UI handled it",
                TraceTime(),
                button,
                inputQueueDelay.TotalMilliseconds);

            _uiDispatcher.Post(() => _logger.LogDebug(
                "Playback trace [{EventTime}]: UI thread was free again {BusyMilliseconds:0.0} ms after the {Button} input",
                TraceTime(),
                _timeProvider.GetElapsedTime(receivedAt).TotalMilliseconds,
                button));
        }

        string TraceTime() => _timeProvider.GetLocalNow().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

        void TraceEngineCommand(string command, long requestedAt, bool expectedIsPlaying)
        {
            if (!_logger.IsEnabled(LogLevel.Debug))
                return;

            var engineCalledAt = _timeProvider.GetTimestamp();
            var input = _lastButtonInput;
            if (input != null && _timeProvider.GetElapsedTime(input.ReceivedAt, requestedAt) > _inputTraceWindow)
                input = null;

            _pendingToggle = new PendingToggle(command, requestedAt, engineCalledAt, expectedIsPlaying, input);
            _logger.LogDebug(
                "Playback trace [{EventTime}]: {Command} sent to VLC, {WaitMilliseconds:0.0} ms after the request",
                TraceTime(),
                command,
                _timeProvider.GetElapsedTime(requestedAt, engineCalledAt).TotalMilliseconds);
        }

        void TraceEngineConfirmation(MediaPlaybackState state)
        {
            if (!_logger.IsEnabled(LogLevel.Debug))
                return;

            var pending = _pendingToggle;
            if (pending == null || state.IsPlaying != pending.ExpectedIsPlaying)
                return;

            _pendingToggle = null;
            var confirmedAt = _timeProvider.GetTimestamp();
            _logger.LogDebug(
                "Playback trace [{EventTime}]: VLC state flag changed {EngineMilliseconds:0.0} ms after {Command} was sent. " +
                "This is only the flag: the sound can play on until the audio output buffer drains",
                TraceTime(),
                _timeProvider.GetElapsedTime(pending.EngineCalledAt, confirmedAt).TotalMilliseconds,
                pending.Command);

            if (pending.Input == null)
                return;

            var sinceInput = _timeProvider.GetElapsedTime(pending.Input.ReceivedAt, confirmedAt);
            _logger.LogDebug(
                "Playback trace [{EventTime}]: {Command} software path from the OS input is {TotalMilliseconds:0.0} ms " +
                "(input queue {InputQueueMilliseconds:0} + click to request {ClickMilliseconds:0.0} + " +
                "request to VLC {WaitMilliseconds:0.0} + VLC flag {EngineMilliseconds:0.0})",
                TraceTime(),
                pending.Command,
                (pending.Input.InputQueueDelay + sinceInput).TotalMilliseconds,
                pending.Input.InputQueueDelay.TotalMilliseconds,
                _timeProvider.GetElapsedTime(pending.Input.ReceivedAt, pending.RequestedAt).TotalMilliseconds,
                _timeProvider.GetElapsedTime(pending.RequestedAt, pending.EngineCalledAt).TotalMilliseconds,
                _timeProvider.GetElapsedTime(pending.EngineCalledAt, confirmedAt).TotalMilliseconds);
        }

        // The engine's length estimate moves while a stream is probed, which made the total flip between two seconds.
        // The catalog duration does not move, so it wins unless a preview shortens what can be played.
        double ResolveDurationSeconds(MediaPlaybackState state)
        {
            var catalogDurationSeconds = CurrentTrack?.Track.Duration ?? 0;
            if (catalogDurationSeconds <= 0)
                return state.DurationSeconds;

            if (_previewDurationSeconds > 0)
                return Math.Min(catalogDurationSeconds, _previewDurationSeconds);

            return catalogDurationSeconds;
        }

        void OnPlaybackStateChanged(MediaPlaybackState state)
        {
            TraceEngineConfirmation(state);
            IsPlaying = state.IsPlaying;
            DurationSeconds = ResolveDurationSeconds(state);
            if (!string.IsNullOrWhiteSpace(state.Error))
                _setErrorMessage(state.Error);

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
                && remoteQueue.OwnsPlayback
                && IsSignedIn
                && currentEntryId != null
                && (!state.IsPlaying || _timeProvider.GetUtcNow() - _lastRemoteCheckpoint >= TimeSpan.FromSeconds(5)))
            {
                _lastRemoteCheckpoint = _timeProvider.GetUtcNow();
                _background.Run(
                    token => CheckpointRemotePlaybackAsync(remoteQueue, currentEntryId.Value, state, token),
                    "Checkpoint remote playback");
            }
        }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            _runLoading(action, cancellationToken);

        void StopPlayback()
        {
            _pendingSeek = null;
            _playback.Stop();
        }

        void ReplaceQueue()
        {
            Queue.ReplaceAll(_queue);
            CommandsChanged?.Invoke();
        }

        void CancelCurrentPlayback() => CancelPlaybackSource(Interlocked.Exchange(ref _playbackCancellation, null));

        static void CancelPlaybackSource(CancellationTokenSource? cancellation)
        {
            if (cancellation == null)
                return;

            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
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

        static string FormatTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"m\:ss", CultureInfo.CurrentCulture);
    }
}
