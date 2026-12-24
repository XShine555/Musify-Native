using Microsoft.Extensions.Logging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.PlayBack.Remote
{
    public sealed class RemoteCheckpoints(
        IRemoteQueue remoteQueue,
        SessionState session,
        IUiDispatcher uiDispatcher,
        BackgroundWork background,
        IErrorReporter errors,
        TimeProvider timeProvider,
        ILogger logger)
    {
        static readonly TimeSpan _interval = TimeSpan.FromSeconds(15);

        Guid? _playedEntryId;

        DateTimeOffset _lastCheckpoint = DateTimeOffset.MinValue;

        public void Begin(Guid entryId, bool isPlaying) => _playedEntryId = isPlaying ? entryId : null;

        public void Observe(Guid entryId, MediaPlayBackState state)
        {
            var hasPlayed = _playedEntryId == entryId;
            _playedEntryId = state.IsPlaying ? entryId : null;

            if (!state.IsPlaying && !hasPlayed)
                return;

            if (state.IsPlaying && timeProvider.GetUtcNow() - _lastCheckpoint < _interval)
                return;

            _lastCheckpoint = timeProvider.GetUtcNow();
            background.Run(token => SendAsync(entryId, state, token), "Checkpoint remote playback");
        }

        async Task SendAsync(Guid entryId, MediaPlayBackState state, CancellationToken cancellationToken)
        {
            var generation = session.Generation;

            try
            {
                await remoteQueue.CheckpointAsync(entryId, state.PositionSeconds, state.IsPlaying, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Remote playback checkpoint failed for queue entry {EntryId}.", entryId);
                uiDispatcher.Post(() =>
                {
                    if (generation == session.Generation)
                        errors.Report(exception);
                });
            }
        }
    }
}
