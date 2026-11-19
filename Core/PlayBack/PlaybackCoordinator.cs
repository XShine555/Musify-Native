using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    /// <summary>
    /// Owns playback for the signed-in and anonymous app: the local queue and stream loading, and the remote queue
    /// mirror (snapshots, operations, polling, checkpoints). The view model forwards state and commands here.
    /// </summary>
    public sealed partial class PlaybackCoordinator : ObservableObject, IAsyncDisposable
    {
        readonly MusifyApiClient? _api;

        readonly IMediaPlayback _playback;

        readonly SessionState _session;

        readonly RemoteQueueClient? _remoteQueue;

        readonly IUiDispatcher _uiDispatcher;

        readonly Func<Func<CancellationToken, Task>, CancellationToken, Task> _runLoading;

        readonly Action<Exception> _setError;

        readonly Action _clearError;

        readonly Action<string> _setErrorMessage;

        readonly Func<IEnumerable<IEnumerable<TrackViewModel>>> _playbackSources;

        readonly Func<PlaybackQueueEntry, PlaybackTrack, TrackViewModel> _createQueueTrack;

        readonly Action _remoteSessionReset;

        readonly ListenTracker? _listenTracker;

        readonly List<TrackViewModel> _queue = [];

        int _queueIndex = -1;

        TrackViewModel? _currentTrack;

        bool _isPlaying;

        bool _isShuffle;

        bool _isRepeat;

        double _volume = 1;

        double _positionSeconds;

        double _seekPositionSeconds;

        double _durationSeconds;

        int _playbackRequestId;

        CancellationTokenSource? _playbackCancellation;

        CancellationTokenSource? _remotePollingCancellation;

        Task? _remotePollingTask;

        readonly TimeProvider _timeProvider;

        DateTimeOffset _lastRemoteCheckpoint = DateTimeOffset.MinValue;

        long _appliedRemoteVersion = -1;

        long _lastRemotePositionRevision = -1;

        Guid? _lastRemoteEntryId;

        Guid? _preparedPlaybackEntryId;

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
            Action remoteSessionReset,
            TimeProvider timeProvider)
        {
            _api = api;
            _timeProvider = timeProvider;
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

            if (api != null)
                _listenTracker = new ListenTracker(
                    (listenId, seconds) => api.Listening.RecordListeningProgressAsync(
                        listenId,
                        seconds,
                        cancellationToken: CancellationToken.None),
                    exception => setError(exception),
                    elapsedSeconds: null);

            _playback.StateChanged += OnPlaybackStateChanged;
            _playback.Ended += OnPlaybackEnded;
            if (_remoteQueue != null)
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

        public bool IsSignedIn => _session.CurrentUser != null;

        internal bool CanControlPlayback => _remoteQueue == null || _remoteQueue.OwnsPlayback || !IsSignedIn;

        public bool IsPlaybackOwnedByThisDevice => _remoteQueue == null || _remoteQueue.OwnsPlayback;

        public bool IsPlayingOnAnotherDevice
        {
            get
            {
                var remoteQueue = _remoteQueue;
                var activeDeviceId = remoteQueue?.Snapshot?.State.ActiveDeviceId;

                return IsSignedIn
                    && remoteQueue != null
                    && activeDeviceId != null
                    && activeDeviceId != remoteQueue.DeviceId;
            }
        }

        public bool CanSeek => HasCurrentTrack && CanControlPlayback;

        public bool HasCurrentTrack => CurrentTrack != null;

        public bool CanTakeOver => IsSignedIn && _remoteQueue != null && IsPlayingOnAnotherDevice;

        public bool HasRemoteQueue => _remoteQueue != null;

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

            if (_remoteQueue != null && IsSignedIn)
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
            if (_remoteQueue != null && IsSignedIn)
            {
                return RunLoadingAsync(async token =>
                {
                    var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                    if (!_remoteQueue.OwnsPlayback || entryId == null)
                        return;

                    _listenTracker?.Interrupt();
                    await ExecuteRemoteOperationAsync(new SeekPlaybackOperation(entryId.Value, position), token);
                }, cancellationToken);
            }

            _listenTracker?.Interrupt();
            _playback.Seek(position);
            return Task.CompletedTask;
        }

        public async Task TogglePlaybackAsync()
        {
            var currentTrack = CurrentTrack;
            if (currentTrack == null)
                return;

            if (_remoteQueue != null && IsSignedIn)
            {
                var entryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || entryId == null)
                    return;

                var shouldPlay = !IsPlaying;
                await RunLoadingAsync(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(
                            new SetPlayingPlaybackOperation(entryId.Value, shouldPlay),
                            token))
                        return;

                    if (shouldPlay && _preparedPlaybackEntryId != entryId)
                    {
                        var resumePosition = _remoteQueue.Snapshot?.State.PositionSeconds ?? PositionSeconds;
                        if (resumePosition >= Math.Max(0, currentTrack.Track.Duration - 0.25))
                            resumePosition = 0;

                        await StartTrackAsync(currentTrack, resumePosition, shouldPlay: true, cancellationToken: token);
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
            if (_remoteQueue == null)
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
            }, CancellationToken.None);
        }

        public async Task ToggleRepeatAsync()
        {
            if (_remoteQueue == null)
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
            }, CancellationToken.None);
        }

        public async Task PlayPreviousAsync()
        {
            if (!IsSignedIn || _queue.Count == 0)
                return;

            if (_remoteQueue != null)
            {
                if (!_remoteQueue.OwnsPlayback)
                    return;

                await RunLoadingAsync(async token =>
                {
                    if (!await ExecuteRemoteOperationAsync(new PreviousPlaybackOperation(), token))
                        return;

                    await StartRemoteSnapshotCurrentAsync(_remoteQueue.Snapshot, startAtBeginning: true, token);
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

            if (_remoteQueue != null)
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
                        _playback.Stop();
                        return;
                    }

                    await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, token);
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
            if (_listenTracker != null)
                await _listenTracker.ResetAsync();

            CancelCurrentPlayback();
            _playback.Stop();
            Interlocked.Increment(ref _playbackRequestId);

            IsShuffle = false;
            IsRepeat = false;
            CurrentTrack = null;
            _queue.Clear();
            Musify.Native.Core.Shared.CollectionExtensions.Clear(Queue);
            CommandsChanged?.Invoke();
        }

        public Task FlushListenProgressAsync() => _listenTracker?.FlushAsync() ?? Task.CompletedTask;

        public Task ResetListenTrackingAsync() => _listenTracker?.ResetAsync() ?? Task.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _playbackRequestId);
            CancelCurrentPlayback();
            _playback.StateChanged -= OnPlaybackStateChanged;
            _playback.Ended -= OnPlaybackEnded;
            if (_remoteQueue != null)
            {
                _remoteQueue.SnapshotChanged -= OnRemoteSnapshotChanged;
                _remoteQueue.Error -= OnRemoteQueueError;
                _remoteQueue.SessionReset -= OnRemoteSessionReset;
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
            _playback.Stop();
            try
            {
                await FlushListenProgressAsync();
            }
            finally
            {
                _listenTracker?.Dispose();
                _playback.Dispose();
                if (_remoteQueue != null)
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

            if (_remoteQueue != null && IsSignedIn && !_remoteQueue.OwnsPlayback)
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
            catch (OperationCanceledException) when (requestCancellation.IsCancellationRequested)
            {
            }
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

        void OnPlaybackEnded()
        {
            var generation = _session.Generation;
            EventTask.Run(
                HandlePlaybackEndedAsync,
                exception =>
                {
                    if (generation == _session.Generation)
                        _setError(exception);
                });
        }

        async Task HandlePlaybackEndedAsync()
        {
            await FlushListenProgressAsync();
            if (!IsSignedIn)
            {
                _playback.Stop();
                _listenTracker?.Interrupt();
                return;
            }

            if (_remoteQueue != null)
            {
                var currentEntryId = _remoteQueue.Snapshot?.State.CurrentEntryId;
                if (!_remoteQueue.OwnsPlayback || currentEntryId == null)
                    return;

                var previousEntryId = currentEntryId.Value;
                if (!await ExecuteRemoteOperationAsync(
                        new EndedPlaybackOperation(previousEntryId),
                        CancellationToken.None))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot?.State.CurrentEntryId == previousEntryId && !snapshot.State.IsPlaying)
                {
                    _preparedPlaybackEntryId = null;
                    _playback.Stop();
                    return;
                }

                await StartRemoteSnapshotCurrentAsync(snapshot, startAtBeginning: true, CancellationToken.None);
                return;
            }

            await PlayNextAsync();
        }

        void OnPlaybackStateChanged(MediaPlaybackState state)
        {
            _listenTracker?.Observe(state);
            IsPlaying = state.IsPlaying;
            PositionSeconds = state.PositionSeconds;
            SeekPositionSeconds = state.PositionSeconds;
            DurationSeconds = state.DurationSeconds;
            if (!string.IsNullOrWhiteSpace(state.Error))
                _setErrorMessage(state.Error);

            var remoteQueue = _remoteQueue;
            var currentEntryId = remoteQueue?.Snapshot?.State.CurrentEntryId;

            if (remoteQueue != null
                && remoteQueue.OwnsPlayback
                && IsSignedIn
                && currentEntryId != null
                && (!state.IsPlaying || _timeProvider.GetUtcNow() - _lastRemoteCheckpoint >= TimeSpan.FromSeconds(5)))
            {
                _lastRemoteCheckpoint = _timeProvider.GetUtcNow();
                _ = CheckpointRemotePlaybackAsync(remoteQueue, currentEntryId.Value, state);
            }
        }

        Task RunLoadingAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken) =>
            _runLoading(action, cancellationToken);

        void ReplaceQueue()
        {
            Musify.Native.Core.Shared.CollectionExtensions.Replace(Queue, _queue);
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
