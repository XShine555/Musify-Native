using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.Support
{
    /// <summary>
    /// A media engine double that records every command and reports state synchronously. Tests can hold
    /// <see cref="PlayAsync"/> with <see cref="PlayGate"/> to model a stream that is still opening.
    /// </summary>
    public sealed class RecordingMediaPlayback : IMediaPlayback
    {
        readonly List<Uri> _playedUris = [];

        readonly List<double?> _previewDurations = [];

        readonly List<(int Count, TaskCompletionSource Source)> _playWaiters = [];

        public IReadOnlyList<Uri> PlayedUris => _playedUris;

        public IReadOnlyList<double?> PreviewDurations => _previewDurations;

        public List<double> Seeks { get; } = [];

        public List<double> Volumes { get; } = [];

        public int PauseCalls { get; private set; }

        public int ResumeCalls { get; private set; }

        public int StopCalls { get; private set; }

        public int DisposeCalls { get; private set; }

        public double DurationSeconds { get; set; } = 200;

        public double PositionSeconds { get; private set; }

        public bool IsPlaying { get; private set; }

        /// <summary>When set, <see cref="PlayAsync"/> waits for this task before reporting playback started.</summary>
        public Task? PlayGate { get; set; }

        public event Action<MediaPlaybackState>? StateChanged;

        public event Action? Ended;

        public async Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken)
        {
            _playedUris.Add(streamUri);
            _previewDurations.Add(previewDurationSeconds);
            ReleasePlayWaiters();

            var gate = PlayGate;

            if (gate != null)
                await gate.WaitAsync(cancellationToken);

            PositionSeconds = 0;
            IsPlaying = true;
            Report();
        }

        /// <summary>Completes once at least <paramref name="count"/> streams have been handed to the engine.</summary>
        public Task WaitForPlayCountAsync(int count)
        {
            var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (_playedUris.Count >= count)
                source.SetResult();
            else
                _playWaiters.Add((count, source));

            return source.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        void ReleasePlayWaiters()
        {
            foreach (var (count, source) in _playWaiters.ToArray())
            {
                if (_playedUris.Count < count)
                    continue;
                _playWaiters.Remove((count, source));
                source.TrySetResult();
            }
        }

        public void Pause()
        {
            PauseCalls++;
            IsPlaying = false;
            Report();
        }

        public void Resume()
        {
            ResumeCalls++;
            IsPlaying = true;
            Report();
        }

        public void Stop()
        {
            StopCalls++;
            IsPlaying = false;
            PositionSeconds = 0;
            Report();
        }

        public void Seek(double positionSeconds)
        {
            Seeks.Add(positionSeconds);
            PositionSeconds = positionSeconds;
            Report();
        }

        public void SetVolume(double volume) => Volumes.Add(volume);

        public void Dispose() => DisposeCalls++;

        /// <summary>Reports engine state as if the decoder advanced to a position, without changing the commanded state.</summary>
        public void Advance(double positionSeconds)
        {
            PositionSeconds = positionSeconds;
            Report();
        }

        /// <summary>Reports an error through the state channel, the way the desktop engine does.</summary>
        public void ReportError(string message) =>
            StateChanged?.Invoke(new MediaPlaybackState(IsPlaying, PositionSeconds, DurationSeconds, message));

        public void RaiseEnded() => Ended?.Invoke();

        void Report() =>
            StateChanged?.Invoke(new MediaPlaybackState(IsPlaying, PositionSeconds, DurationSeconds, Error: null));
    }
}
