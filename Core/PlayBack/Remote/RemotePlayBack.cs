using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Operations;
using Musify.Native.Core.Models.PlayBack.Settings;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack.Devices;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class RemotePlayBack : ObservableObject, IPlayBackMode
    {
        const double TrackEndToleranceSeconds = 0.25;

        readonly IRemoteQueue _remoteQueue;

        readonly TrackPlayer _player;

        readonly NowPlaying _nowPlaying;

        readonly PlayBackQueue _queue;

        readonly PlayBackDeviceDirectory _devices;

        readonly IPlayBackSourceProvider _sources;

        readonly SessionState _session;

        readonly IUiDispatcher _uiDispatcher;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly ILoadingScope _loading;

        readonly RemoteQueueMirror _mirror;

        readonly RemoteCheckpoints _checkpoints;

        readonly RemoteQueuePolling _polling;

        public RemotePlayBack(
            IRemoteQueue remoteQueue,
            TrackPlayer player,
            NowPlaying nowPlaying,
            PlayBackQueue queue,
            PlayBackDeviceDirectory devices,
            IPlayBackSourceProvider sources,
            IQueueTrackFactory queueTracks,
            ITrackLikes likes,
            SessionState session,
            IUiDispatcher uiDispatcher,
            BackgroundWork background,
            IErrorReporter errors,
            ILoadingScope loading,
            TimeProvider timeProvider,
            ILogger<RemotePlayBack> logger)
        {
            _remoteQueue = remoteQueue;
            _player = player;
            _nowPlaying = nowPlaying;
            _queue = queue;
            _devices = devices;
            _sources = sources;
            _session = session;
            _uiDispatcher = uiDispatcher;
            _background = background;
            _errors = errors;
            _loading = loading;
            _polling = new RemoteQueuePolling(remoteQueue, logger);
            _checkpoints = new RemoteCheckpoints(
                remoteQueue,
                session,
                uiDispatcher,
                background,
                errors,
                timeProvider,
                logger);
            _mirror = new RemoteQueueMirror(
                remoteQueue,
                player,
                nowPlaying,
                queue,
                new QueueRowBuilder(queueTracks, new QueueRowActions(this, likes)),
                session,
                uiDispatcher,
                timeProvider);

            _remoteQueue.SnapshotChanged += OnSnapshotChanged;
            _remoteQueue.Error += OnQueueError;
            _remoteQueue.SessionReset += OnSessionReset;
        }

        public bool IsPlayBackOwnedByThisDevice => _remoteQueue.OwnsPlayBack;

        public bool IsPlayingOnAnotherDevice =>
            _session.IsSignedIn && (ActiveDeviceId ?? _remoteQueue.DeviceId) != _remoteQueue.DeviceId;

        internal Guid? CurrentEntryId => _remoteQueue.Snapshot?.State.CurrentEntryId;

        Guid? ActiveDeviceId => _remoteQueue.Snapshot?.State.ActiveDeviceId;

        bool HasReachableOwner
        {
            get
            {
                var activeDeviceId = ActiveDeviceId;

                return activeDeviceId.HasValue
                    && (activeDeviceId == _remoteQueue.DeviceId || !_devices.IsKnownOffline(activeDeviceId.Value));
            }
        }

        public Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            StartAsync(_sources.FindContext(track), new TrackPlayBackStart(track.Id), cancellationToken);

        public async Task StartAsync(
            PlayBackContext context,
            PlayBackStart start,
            CancellationToken cancellationToken)
        {
            if (IsPlayingOnAnotherDevice && HasReachableOwner)
            {
                _errors.Report(new UserMessageException(UiText.PlayBackActiveOnAnotherDevice));
                return;
            }

            await RunAsync(
                new StartPlayBackOperation(context, start, _queue.IsShuffle),
                async (snapshot, token) =>
                {
                    if (!_remoteQueue.OwnsPlayBack)
                    {
                        _errors.Report(new UserMessageException(UiText.DeviceDidNotBecomeActive));
                        return;
                    }

                    await StartCurrentAsync(snapshot, startAtBeginning: true, token);
                },
                cancellationToken);
        }

        public Task TakeOverAsync(CancellationToken cancellationToken) =>
            RunAsync(
                new TakeOverPlayBackOperation(),
                (snapshot, token) => StartCurrentAsync(snapshot, startAtBeginning: false, token),
                cancellationToken);

        public Task SelectEntryAsync(Guid entryId, CancellationToken cancellationToken) =>
            RunAsync(
                new SelectPlayBackOperation(entryId),
                (snapshot, token) => StartCurrentAsync(snapshot, startAtBeginning: true, token),
                cancellationToken);

        public async Task TogglePlayBackAsync(TrackViewModel currentTrack, CancellationToken cancellationToken)
        {
            var entryId = CurrentEntryId;
            if (!entryId.HasValue)
                return;

            var shouldPlay = !_nowPlaying.IsPlaying;
            if (shouldPlay && !HasReachableOwner)
            {
                await TakeOverAsync(cancellationToken);
                if (!_remoteQueue.OwnsPlayBack)
                    return;
            }

            var setPlaying = new SetPlayingPlayBackOperation(entryId.Value, shouldPlay);
            if (_remoteQueue.OwnsPlayBack)
            {
                if (shouldPlay && !_player.IsPrepared(entryId))
                {
                    await RunAsync(
                        setPlaying,
                        (_, token) => ResumeUnpreparedTrackAsync(currentTrack, token),
                        cancellationToken);
                    return;
                }

                if (shouldPlay)
                    _player.Resume();
                else
                    _player.Pause();
            }

            Sync(setPlaying, "Sync remote play state");
        }

        public Task PlayPreviousAsync(CancellationToken cancellationToken) =>
            RunAsync(
                new PreviousPlayBackOperation(),
                (snapshot, token) => StartCurrentAsync(snapshot, startAtBeginning: true, token),
                cancellationToken);

        public Task PlayNextAsync(CancellationToken cancellationToken)
        {
            var entryId = CurrentEntryId;

            return entryId.HasValue
                ? AdvanceAsync(new NextPlayBackOperation(entryId.Value), entryId.Value, cancellationToken)
                : Task.CompletedTask;
        }

        public void Seek(double positionSeconds)
        {
            var entryId = CurrentEntryId;
            if (!entryId.HasValue)
                return;

            _mirror.Seek(positionSeconds);
            Sync(new SeekPlayBackOperation(entryId.Value, positionSeconds), "Sync remote seek");
        }

        public Task ToggleShuffleAsync(CancellationToken cancellationToken) =>
            ChangeSettingAsync(new ShufflePlayBackSetting(!_queue.IsShuffle), cancellationToken);

        public Task ToggleRepeatAsync(CancellationToken cancellationToken)
        {
            var repeat = _queue.IsRepeat ? PlayBackRepeatMode.Off : PlayBackRepeatMode.Track;

            return ChangeSettingAsync(new RepeatPlayBackSetting(repeat), cancellationToken);
        }

        public Task ToggleAutoplayAsync(CancellationToken cancellationToken) => _queue.IsAutoplayEnabled.HasValue
            ? ChangeSettingAsync(new AutoplayPlayBackSetting(!_queue.IsAutoplayEnabled.Value), cancellationToken)
            : Task.CompletedTask;

        public void OnEngineStateChanged(MediaPlayBackState state)
        {
            var entryId = CurrentEntryId;
            var isPrepared = _player.IsPrepared(entryId);
            if (!_remoteQueue.OwnsPlayBack || !_player.TryObserve(state))
                return;

            if (entryId.HasValue && isPrepared)
                _checkpoints.Observe(entryId.Value, state with { PositionSeconds = _nowPlaying.PositionSeconds });
        }

        public async Task OnEngineEndedAsync(CancellationToken cancellationToken)
        {
            var entryId = CurrentEntryId;
            if (!entryId.HasValue || !_player.IsPrepared(entryId))
                return;

            _player.RequestListenFlush();

            if (_remoteQueue.OwnsPlayBack)
                await AdvanceAsync(new EndedPlayBackOperation(entryId.Value), entryId.Value, cancellationToken);
        }

        public void ApplySnapshot(PlayBackSnapshot snapshot)
        {
            if (!_mirror.TryShow(snapshot))
                return;

            _devices.ShowActiveDevice(ActiveDeviceId);
            NotifyOwnershipChanged();
        }

        public void StartPolling(CancellationToken cancellationToken) => _polling.Start(cancellationToken);

        public void CancelPolling() => _polling.Cancel();

        public void StopFollowing()
        {
            _polling.Cancel();
            _mirror.StopClock();
        }

        public Task StopAsync()
        {
            _remoteQueue.SnapshotChanged -= OnSnapshotChanged;
            _remoteQueue.Error -= OnQueueError;
            _remoteQueue.SessionReset -= OnSessionReset;
            _mirror.StopClock();

            return _polling.StopAsync();
        }

        internal Task RunAsync(PlayBackOperation operation, CancellationToken cancellationToken) =>
            RunAsync(operation, (_, _) => Task.CompletedTask, cancellationToken);

        internal async Task RunAsync(
            PlayBackOperation operation,
            Func<PlayBackSnapshot, CancellationToken, Task> onApplied,
            CancellationToken cancellationToken)
        {
            if (!_session.IsSignedIn)
                return;

            await _loading.RunAsync(async token =>
            {
                if (!await ExecuteAsync(operation, token))
                    return;

                var snapshot = _remoteQueue.Snapshot;
                if (snapshot == null)
                    return;

                ApplySnapshot(snapshot);
                await onApplied(snapshot, token);
            }, cancellationToken);
        }

        internal async Task StartCurrentAsync(
            PlayBackSnapshot snapshot,
            bool startAtBeginning,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.OwnsPlayBack)
                return;

            var entryId = snapshot.State.CurrentEntryId;
            if (!entryId.HasValue)
            {
                _player.Unload();
                return;
            }

            var track = _queue.Find(entryId.Value);
            if (track == null)
                return;

            if (!snapshot.State.IsPlaying)
            {
                ShowPausedTrack(track, snapshot.State.PositionSeconds);
                return;
            }

            await StartTrackAsync(track, startAtBeginning ? 0 : snapshot.State.PositionSeconds, cancellationToken);
        }

        async Task StartTrackAsync(
            TrackViewModel track,
            double startPositionSeconds,
            CancellationToken cancellationToken)
        {
            if (!_remoteQueue.OwnsPlayBack)
                return;

            await _player.PlayAsync(track, startPositionSeconds, cancellationToken);

            if (track.QueueEntryId.HasValue && _player.IsPrepared(track.QueueEntryId))
                _checkpoints.Begin(track.QueueEntryId.Value, _nowPlaying.IsPlaying);
        }

        Task ResumeUnpreparedTrackAsync(TrackViewModel track, CancellationToken cancellationToken)
        {
            var position = _nowPlaying.PositionSeconds;
            var isAtTheEnd = position >= Math.Max(0, track.Track.Duration - TrackEndToleranceSeconds);

            return StartTrackAsync(track, isAtTheEnd ? 0 : position, cancellationToken);
        }

        Task AdvanceAsync(PlayBackOperation operation, Guid previousEntryId, CancellationToken cancellationToken) =>
            RunAsync(
                operation,
                (snapshot, token) =>
                {
                    if (snapshot.State.CurrentEntryId != previousEntryId || snapshot.State.IsPlaying)
                        return StartCurrentAsync(snapshot, startAtBeginning: true, token);

                    _player.Unload();

                    return Task.CompletedTask;
                },
                cancellationToken);

        Task ChangeSettingAsync(PlayBackSetting setting, CancellationToken cancellationToken) =>
            RunAsync(new SettingsPlayBackOperation([setting]), cancellationToken);

        async Task<bool> ExecuteAsync(PlayBackOperation operation, CancellationToken cancellationToken)
        {
            if (await _remoteQueue.ExecuteAsync(operation, cancellationToken))
                return true;

            _errors.Report(new UserMessageException(UiText.RemoteQueueChanged));

            return false;
        }

        void Sync(PlayBackOperation operation, string description) =>
            _background.Run(token => ExecuteAsync(operation, token), description);

        void ShowPausedTrack(TrackViewModel track, double positionSeconds)
        {
            _player.Unload();

            _nowPlaying.IsPlaying = false;
            _nowPlaying.DurationSeconds = track.Track.Duration;
            _nowPlaying.ShowPosition(Math.Clamp(positionSeconds, 0, _nowPlaying.DurationSeconds));
        }

        void OnSnapshotChanged()
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                var snapshot = _remoteQueue.Snapshot;
                if (snapshot != null && generation == _session.Generation && _session.IsSignedIn)
                    ApplySnapshot(snapshot);
            });
        }

        void OnQueueError(Exception exception)
        {
            var generation = _session.Generation;

            _uiDispatcher.Post(() =>
            {
                if (generation == _session.Generation)
                    _errors.Report(exception);
            });
        }

        void OnSessionReset() =>
            _uiDispatcher.Post(() =>
            {
                _player.Discard();
                _nowPlaying.Clear();
                _queue.Clear();
                _mirror.Reset();
                _devices.Reset();
                NotifyOwnershipChanged();
            });

        void NotifyOwnershipChanged()
        {
            OnPropertyChanged(nameof(IsPlayBackOwnedByThisDevice));
            OnPropertyChanged(nameof(IsPlayingOnAnotherDevice));
            _nowPlaying.NotifyCommandsChanged();
        }
    }
}
