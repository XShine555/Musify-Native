using System.Globalization;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Playback;

namespace Musify.Native.Playback
{
    // Latency trace for the pause and resume buttons. It covers the software path only: from the command to the
    // engine's state flag. It cannot see the sound itself, which keeps playing until the audio output buffer drains.
    // Every line carries the wall-clock time at which the event happened, so a line that shows up late in the log
    // can be told apart from an event that really was late.
    sealed class TracingMediaPlayback : IMediaPlayback
    {
        readonly IMediaPlayback _engine;

        readonly TimeProvider _timeProvider;

        readonly ILogger<TracingMediaPlayback> _logger;

        PendingCommand? _pendingCommand;

        public TracingMediaPlayback(
            IMediaPlayback engine,
            TimeProvider timeProvider,
            ILogger<TracingMediaPlayback> logger)
        {
            _engine = engine;
            _timeProvider = timeProvider;
            _logger = logger;

            _engine.StateChanged += OnEngineStateChanged;
            _engine.Ended += OnEngineEnded;
        }

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended;

        public Task PrepareAsync(CancellationToken cancellationToken) => _engine.PrepareAsync(cancellationToken);

        public Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken) =>
            _engine.PlayAsync(streamUri, previewDurationSeconds, cancellationToken);

        public void Pause()
        {
            BeginCommand("Pause", expectedIsPlaying: false);
            _engine.Pause();
        }

        public void Resume()
        {
            BeginCommand("Resume", expectedIsPlaying: true);
            _engine.Resume();
        }

        public void Stop() => _engine.Stop();

        public void Seek(double positionSeconds) => _engine.Seek(positionSeconds);

        public void SetVolume(double volume) => _engine.SetVolume(volume);

        public void Dispose()
        {
            _engine.StateChanged -= OnEngineStateChanged;
            _engine.Ended -= OnEngineEnded;
            _engine.Dispose();
        }

        void BeginCommand(string command, bool expectedIsPlaying)
        {
            _pendingCommand = new PendingCommand(command, _timeProvider.GetTimestamp(), expectedIsPlaying);
            _logger.LogDebug("Playback trace [{EventTime}]: {Command} sent to the engine", EventTime(), command);
        }

        void OnEngineStateChanged(MediaPlaybackState state)
        {
            ConfirmCommand(state);
            StateChanged?.Invoke(state);
        }

        void OnEngineEnded() => Ended?.Invoke();

        void ConfirmCommand(MediaPlaybackState state)
        {
            var pending = _pendingCommand;
            if (pending == null || state.IsPlaying != pending.ExpectedIsPlaying)
                return;

            _pendingCommand = null;
            _logger.LogDebug(
                "Playback trace [{EventTime}]: engine state flag changed {EngineMilliseconds:0.0} ms after {Command} " +
                "was sent. This is only the flag: the sound can play on until the audio output buffer drains",
                EventTime(),
                _timeProvider.GetElapsedTime(pending.SentAt).TotalMilliseconds,
                pending.Command);
        }

        string EventTime() => _timeProvider.GetLocalNow().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

        sealed record PendingCommand(string Command, long SentAt, bool ExpectedIsPlaying);
    }
}
