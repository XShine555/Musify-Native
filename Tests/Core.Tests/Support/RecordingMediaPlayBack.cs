using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class RecordingMediaPlayBack : IMediaPlayBack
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

        public Task? PlayGate { get; set; }

        public event Action<MediaPlayBackState>? StateChanged;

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

        public Task PrepareAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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

        public void Advance(double positionSeconds)
        {
            PositionSeconds = positionSeconds;
            Report();
        }

        public void ReportError(string message)
        {
            IsPlaying = false;
            PositionSeconds = 0;
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying: false, 0, 0, message));
        }

        public void RaiseEnded() => Ended?.Invoke();

        void Report() =>
            StateChanged?.Invoke(new MediaPlayBackState(IsPlaying, PositionSeconds, DurationSeconds, Error: null));
    }
}
