using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Api;
using Native.Core.Models.PlayBack;
using Native.Core.Models.PlayBack.Contexts;
using Native.Core.Models.PlayBack.Operations;
using Native.Core.Models.PlayBack.Settings;
using Native.Core.Models.PlayBack.Starts;
using Native.Core.Services.Ui;
using Native.Core.Shared;
using Native.Core.State.Session;
using Native.Core.ViewModels;

namespace Native.Core.PlayBack
{
    /// <summary>
    /// Owns playback for the signed-in and anonymous app: the local queue and stream loading, and the remote queue
    /// mirror (snapshots, operations, polling, checkpoints). The view model forwards state and commands here.
    /// </summary>
    public sealed partial class PlaybackCoordinator : ObservableObject
    {
        private readonly MusifyApiClient? _api;

        private readonly IMediaPlayback _playback;

        private readonly SessionState _session;

        private readonly RemoteQueueClient? _remoteQueue;

        private readonly IUiDispatcher _uiDispatcher;

        private readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoading;

        private readonly Action<Exception> _setError;

        private readonly Action _clearError;

        private readonly Action<string> _setErrorMessage;

        private readonly Func<IEnumerable<IEnumerable<TrackViewModel>>> _playbackSources;

        private readonly Func<PlaybackQueueEntry, PlaybackTrack, TrackViewModel> _createQueueTrack;

        private readonly Action _remoteSessionReset;

        private readonly ListenTracker? _listenTracker;

        private readonly List<TrackViewModel> _queue = [];

        private int _queueIndex = -1;

        private TrackViewModel? _currentTrack;

        private bool _isPlaying;

        private bool _isShuffle;

        private bool _isRepeat;

        private double _volume = 1;

        private double _positionSeconds;

        private double _seekPositionSeconds;

        private double _durationSeconds;

        private int _playbackRequestId;

        private CancellationTokenSource? _playbackCancellation;

        private CancellationTokenSource? _remotePollingCancellation;

        private Task? _remotePollingTask;

        private DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;

        private long _appliedRemoteVersion = -1;

        private long _lastRemotePositionRevision = -1;

        private Guid? _lastRemoteEntryId;

        private Guid? _preparedPlaybackEntryId;

        public PlaybackCoordinator(
            MusifyApiClient? api,
            IMediaPlayback playback,
            SessionState session,
            RemoteQueueClient? remoteQueue,
            IUiDispatcher uiDispatcher,
            Func<Func<CancellationToken, Task>, CancellationToken, Task> runLoading,
            Action<Exception> setError,
            Action clearError,
            Action<string> setErrorMessage,
            Func<IEnumerable<IEnumerable<TrackViewModel>>> playbackSources,
            Func<PlaybackQueueEntry, PlaybackTrack, TrackViewModel> createQueueTrack,
            Action remoteSessionReset)
        {
            _api = api;
            _playback = playback;
            _session = session;
            _remoteQueue = remoteQueue;
            _uiDispatcher = uiDispatcher;
            _runLoading = runLoading;
            _setError = setError;
            _clearError = clearError;
            _setErrorMessage = setErrorMessage;
            _playbackSources = playbackSources;
            _createQueueTrack = createQueueTrack;
            _remoteSessionReset = remoteSessionReset;

            if (api is not null)
                _listenTracker = new ListenTracker(
                    (listenId, seconds) => api.Listening.RecordListeningProgressAsync(
                        listenId,
                        seconds,
                        cancellationToken: CancellationToken.None),
                    exception => setError(exception),
                    elapsedSeconds: null);

            _playback.StateChanged += OnPlaybackStateChanged;
            _playback.Ended += OnPlaybackEnded;
            if (_remoteQueue is not null)
            {
                _remoteQueue.SnapshotChanged += OnRemoteSnapshotChanged;
                _remoteQueue.Error += OnRemoteQueueError;
                _remoteQueue.SessionReset += OnRemoteSessionReset;
            }
        }

        /// <summary>Raised when command availability may have changed; the view model re-evaluates its playback commands.</summary>
        public event Action? CommandsChanged;

        public ObservableCollection<TrackViewModel> Queue { get; } = [];

        public IReadOnlyList<TrackViewModel> CurrentQueue => _queue;

        public bool IsSignedIn => _session.CurrentUser is not null;

        internal bool CanControlPlayback => _remoteQueue is null || _remoteQueue.OwnsPlayback || !IsSignedIn;

        public bool IsPlaybackOwnedByThisDevice => _remoteQueue is null || _remoteQueue.OwnsPlayback;

        public bool IsPlayingOnAnotherDevice
        {
            get
            {
                var remoteQueue = _remoteQueue;
                return IsSignedIn
                    && remoteQueue is not null
                    && remoteQueue.Snapshot?.State.ActiveDeviceId is { } activeDeviceId
                    && activeDeviceId != remoteQueue.DeviceId;
            }
        }

        public bool CanSeek => HasCurrentTrack && CanControlPlayback;

        public bool HasCurrentTrack => CurrentTrack is not null;

        public bool CanTakeOver => IsSignedIn && _remoteQueue is not null && IsPlayingOnAnotherDevice;

        public bool HasRemoteQueue => _remoteQueue is not null;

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
                if (SetProperty(ref _volume, Math.Clamp(value, 0, 1)))
                    _playback.SetVolume(_volume);
            }
        }

        public double PositionSeconds
        {
            get => _positionSeconds;
            private set
            {
                if (SetProperty(ref _positionSeconds, value))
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

            if (_remoteQueue is not null && IsSignedIn)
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
                    cancellationToken: CancellationToken.None);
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
                cancellationToken: CancellationToken.None);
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
                cancellationToken: CancellationToken.None);
        }

        public Task SeekAsync(double positionSeconds, CancellationToken cancellationToken)
        {
            if (!CanSeek)
                return Task.CompletedTask;

            var position = Math.Clamp(positionSeconds, 0, DurationSeconds);
            if (_remoteQueue is not null && IsSignedIn)
            {
                return RunLoading(async token =>
                {
                    if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } entryId)
                        return;

                    _listenTracker?.Interrupt();
                    await ExecuteRemoteOperationAsync(new SeekPlaybackOperation(entryId, position), token);
                }, cancellationToken);
            }

            _listenTracker?.Interrupt();
            _playback.Seek(position);
            return Task.CompletedTask;
        }

        public async Task TogglePlaybackAsync()
        {
            var currentTrack = CurrentTrack;
            if (currentTrack is null)
                return;

            if (_remoteQueue is not null && IsSignedIn)
            {
                if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } entryId)
                    return;

                var shouldPlay = !IsPlaying;
                await RunLoading(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(new SetPlayingPlaybackOperation(entryId, shouldPlay), token))
                        return;

                    if (shouldPlay && _preparedPlaybackEntryId != entryId)
                    {
                        var resumePosition = _remoteQueue.Snapshot?.State.PositionSeconds ?? PositionSeconds;
                        if (resumePosition >= Math.Max(0, currentTrack.Track.Duration - 0.25))
                            resumePosition = 0;

                        await StartTrackAsync(currentTrack, resumePosition, true, token);
                    }
                    else if (shouldPlay)
                        _playback.Resume();
                    else
                    {
                        _playback.Pause();
                        _ = FlushListenProgressAsync();
                    }
                }, cancellationToken: CancellationToken.None);
                return;
            }

            if (IsPlaying)
            {
                _playback.Pause();
                _ = FlushListenProgressAsync();
            }
            else if (PositionSeconds > 0)
                _playback.Resume();
            else
                await PlayTrackAsync(currentTrack);
        }

        public async Task ToggleShuffleAsync()
        {
            if (_remoteQueue is null)
            {
                IsShuffle = !IsShuffle;
                return;
            }

            if (!_remoteQueue.OwnsPlayback)
                return;

            await RunLoading(async token =>
            {
                var change = new ShufflePlaybackSetting(!IsShuffle);
                await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
            }, CancellationToken.None);
        }

        public async Task ToggleRepeatAsync()
        {
            if (_remoteQueue is null)
            {
                IsRepeat = !IsRepeat;
                return;
            }

            if (!_remoteQueue.OwnsPlayback)
                return;

            await RunLoading(async token =>
            {
                var change = new RepeatPlaybackSetting(IsRepeat ? PlaybackRepeatMode.Off : PlaybackRepeatMode.Track);
                await ExecuteRemoteOperationAsync(new SettingsPlaybackOperation([change]), token);
            }, CancellationToken.None);
        }

        public async Task PlayPreviousAsync()
        {
            if (!IsSignedIn || _queue.Count == 0)
                return;

            if (_remoteQueue is not null)
            {
                if (!_remoteQueue.OwnsPlayback)
                    return;

                await RunLoading(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(new PreviousPlaybackOperation(), token))
                        return;

                    await StartRemoteSnapshotCurrentAsync(_remoteQueue.Snapshot, token, startAtBeginning: true);
                }, CancellationToken.None);
                return;
            }

            _queueIndex = Math.Max(0, _queueIndex - 1);
            await StartTrackAsync(
                _queue[_queueIndex],
                startPositionSeconds: 0,
                shouldPlay: true,
                cancellationToken: CancellationToken.None);
        }

        public async Task PlayNextAsync()
        {
            if (!IsSignedIn || _queue.Count == 0)
                return;

            if (_remoteQueue is not null)
            {
                if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } currentEntryId)
                    return;

                await RunLoading(async token =>
                {
                    var previousEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                    if (!await ExecuteRemoteOperationAsync(new NextPlaybackOperation(currentEntryId), token))
                        return;

                    var snapshot = _remoteQueue.Snapshot;
                    if (snapshot is not null
                        && snapshot.State.CurrentEntryId == previousEntryId
                        && !snapshot.State.IsPlaying)
                    {
                        _preparedPlaybackEntryId = null;
                        _playback.Stop();
                        return;
                    }

                    await StartRemoteSnapshotCurrentAsync(snapshot, token, startAtBeginning: true);
                }, CancellationToken.None);
                return;
            }

            if (_queueIndex >= _queue.Count - 1 && !IsRepeat)
            {
                _playback.Stop();
                _listenTracker?.Interrupt();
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
                cancellationToken: CancellationToken.None);
        }

        /// <summary>Called when the signed-in account changes: cancels in-flight playback and remote polling.</summary>
        public void OnIdentityChanged()
        {
            _remotePollingCancellation?.Cancel();
            CancelCurrentPlayback();
            Interlocked.Increment(ref _playbackRequestId);
        }

        /// <summary>Clears private playback state when the viewer signs out or changes accounts.</summary>
        public async Task ResetPrivateStateAsync()
        {
            _remotePollingCancellation?.Cancel();
            if (_listenTracker is not null)
                await _listenTracker.ResetAsync();

            CancelCurrentPlayback();
            _playback.Stop();
            Interlocked.Increment(ref _playbackRequestId);

            IsShuffle = false;
            IsRepeat = false;
            CurrentTrack = null;
            _queue.Clear();
            Native.Core.Shared.CollectionExtensions.Clear(Queue);
            CommandsChanged?.Invoke();
        }

        public Task FlushListenProgressAsync() => _listenTracker?.FlushAsync() ?? Task.CompletedTask;

        public Task ResetListenTrackingAsync() => _listenTracker?.ResetAsync() ?? Task.CompletedTask;

        public async Task DisposeAsync()
        {
            Interlocked.Increment(ref _playbackRequestId);
            CancelCurrentPlayback();
            _playback.StateChanged -= OnPlaybackStateChanged;
            _playback.Ended -= OnPlaybackEnded;
            if (_remoteQueue is not null)
            {
                _remoteQueue.SnapshotChanged -= OnRemoteSnapshotChanged;
                _remoteQueue.Error -= OnRemoteQueueError;
                _remoteQueue.SessionReset -= OnRemoteSessionReset;
            }

            _remotePollingCancellation?.Cancel();
            if (_remotePollingTask is not null)
            {
                try
                {
                    await _remotePollingTask;
                }
                catch (OperationCanceledException) { }
            }

            _remotePollingCancellation?.Dispose();
            _playback.Stop();
            try
            {
                await FlushListenProgressAsync();
            }
            finally
            {
                _playback.Dispose();
                if (_remoteQueue is not null)
                    await _remoteQueue.DisposeAsync();
            }
        }

        private async Task StartTrackAsync(
            TrackViewModel track,
            double startPositionSeconds,
            bool shouldPlay,
            CancellationToken cancellationToken)
        {
            if (!track.CanPlay)
                return;

            if (_remoteQueue is not null && IsSignedIn && !_remoteQueue.OwnsPlayback)
                return;

            using var lease = _session.Capture(cancellationToken, requireSignedIn: false);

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

                _playback.Stop();
                var stream = await _api!.Tracks.GetTrackStreamAsync(track.Id, requestCancellation.Token);
                lease.ThrowIfStale();
                if (requestId != Volatile.Read(ref _playbackRequestId))
                    return;

                var uri = BuildStreamUri(stream);
                _listenTracker?.Begin(stream.ListenId);
                await _playback.PlayAsync(uri, stream.PreviewDurationSeconds ?? 0, requestCancellation.Token);
                lease.ThrowIfStale();

                if (startPositionSeconds > 0)
                    _playback.Seek(startPositionSeconds);

                if (!shouldPlay)
                    _playback.Pause();

                _preparedPlaybackEntryId = track.QueueEntryId;
            }
            catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested) { }
            catch (Exception exception)
            {
                if (requestId == Volatile.Read(ref _playbackRequestId))
                {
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

        private async void OnPlaybackEnded()
        {
            var generation = _session.Generation;
            try
            {
                await FlushListenProgressAsync();
                if (!IsSignedIn)
                {
                    _playback.Stop();
                    _listenTracker?.Interrupt();
                    return;
                }

                if (_remoteQueue is not null)
                {
                    if (!_remoteQueue.OwnsPlayback || _remoteQueue.Snapshot?.State.CurrentEntryId is not { } currentEntryId)
                        return;

                    var previousEntryId = currentEntryId;
                    if (!await ExecuteRemoteOperationAsync(
                            new EndedPlaybackOperation(currentEntryId),
                            CancellationToken.None))
                        return;

                    var snapshot = _remoteQueue.Snapshot;
                    if (snapshot?.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
                    {
                        _preparedPlaybackEntryId = null;
                        _playback.Stop();
                        return;
                    }

                    await StartRemoteSnapshotCurrentAsync(snapshot, CancellationToken.None, startAtBeginning: true);
                    return;
                }

                await PlayNextAsync();
            }
            catch (Exception exception)
            {
                if (generation == _session.Generation)
                    _setError(exception);
            }
        }

        private void OnPlaybackStateChanged(MediaPlaybackState state)
        {
            _listenTracker?.Observe(state);
            IsPlaying = state.IsPlaying;
            PositionSeconds = state.PositionSeconds;
            SeekPositionSeconds = state.PositionSeconds;
            DurationSeconds = state.DurationSeconds;
            if (!string.IsNullOrWhiteSpace(state.Error))
                _setErrorMessage(state.Error);

            if (_remoteQueue is { OwnsPlayback: true } remoteQueue
                && IsSignedIn
                && remoteQueue.Snapshot?.State.CurrentEntryId is { } entryId
                && (!state.IsPlaying || DateTimeOffset.UtcNow - _lastRemoteCheckpoint >= TimeSpan.FromSeconds(5)))
            {
                _lastRemoteCheckpoint = DateTimeOffset.UtcNow;
                _ = CheckpointRemotePlaybackAsync(remoteQueue, entryId, state);
            }
        }

        private Task RunLoading(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            _runLoading(action, cancellationToken);

        private void ReplaceQueue()
        {
            Native.Core.Shared.CollectionExtensions.Replace(Queue, _queue);
            CommandsChanged?.Invoke();
        }

        private void CancelCurrentPlayback() => CancelPlaybackSource(Interlocked.Exchange(ref _playbackCancellation, null));

        private static void CancelPlaybackSource(CancellationTokenSource? cancellation)
        {
            if (cancellation is null)
                return;

            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException) { }
        }

        private static Uri BuildStreamUri(TrackStream stream)
        {
            var builder = new UriBuilder(stream.ManifestUrl);
            var query = builder.Query.TrimStart('?');
            builder.Query = string.IsNullOrEmpty(query)
                ? $"t={Uri.EscapeDataString(stream.Ticket)}"
                : $"{query}&t={Uri.EscapeDataString(stream.Ticket)}";
            return builder.Uri;
        }

        private static string FormatTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"m\:ss");
    }
}
