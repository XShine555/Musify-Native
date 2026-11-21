using System;
using System.Threading;
using System.Threading.Tasks;
using Musify.Native.Platforms.Desktop;

namespace Musify.Native.AudioBenchmarks
{
    // Measures the desktop adapter (VlcMediaPlayback) as the playback coordinator sees it: how long each command
    // blocks the UI thread, and how long until the adapter reports the matching state back.
    sealed class AdapterBenchmarkSuite(MetricCollector metrics, Uri streamUri, int iterationCount)
    {
        const string StartupGroup = "Startup";

        const string PlayGroup = "Play";

        const string PauseGroup = "Pause";

        const string ResumeGroup = "Resume";

        const string SeekGroup = "Seek";

        const string StopGroup = "Stop and volume";

        const double SeekTargetSeconds = 60;

        const double SeekToleranceSeconds = 1;

        const int EngineCreationCount = 5;

        static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(1500);

        static readonly TimeSpan _shortDelay = TimeSpan.FromMilliseconds(500);

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            await MeasureEngineStartupAsync(cancellationToken);

            var probe = await PlaybackProbe.CreateAsync();
            try
            {
                await probe.Playback.PrepareAsync(cancellationToken);
                for (var iteration = 0; iteration < iterationCount; iteration++)
                {
                    await MeasureIterationAsync(probe, cancellationToken);
                }
            }
            finally
            {
                await probe.DisposeAsync();
            }
        }

        // Plays several tracks back to back on one engine, and measures the commands on each one. Tells whether the
        // engine gets slower after it has already played something.
        public async Task RunSequencesAsync(int sequenceCount, int trackCount, CancellationToken cancellationToken)
        {
            for (var sequence = 0; sequence < sequenceCount; sequence++)
            {
                var probe = await PlaybackProbe.CreateAsync();
                try
                {
                    await probe.Playback.PrepareAsync(cancellationToken);
                    for (var track = 1; track <= trackCount; track++)
                    {
                        await MeasureTrackAsync(probe, track, cancellationToken);
                    }

                    await MeasureStopAsync(probe, $" (after {trackCount} tracks)", cancellationToken);
                }
                finally
                {
                    await probe.DisposeAsync();
                }
            }
        }

        async Task MeasureTrackAsync(PlaybackProbe probe, int track, CancellationToken cancellationToken)
        {
            var suffix = $" - track {track}";
            var situation = track == 1 ? "from stopped" : "switching track while playing";

            await MeasurePlayAsync(probe, suffix, situation, cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasurePauseAsync(probe, suffix, cancellationToken);
            await Task.Delay(_shortDelay, cancellationToken);

            await MeasureResumeAsync(probe, suffix, cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasureSeekAsync(probe, suffix, cancellationToken);
            await Task.Delay(_shortDelay, cancellationToken);

            await MeasureVolumeAsync(probe, suffix);
        }

        async Task MeasureEngineStartupAsync(CancellationToken cancellationToken)
        {
            const string firstMeaning = "First engine load in this process: native libvlc load and plugin scan.";
            const string nextMeaning = "Creating another engine after the native library is already loaded.";

            for (var iteration = 0; iteration < Math.Min(iterationCount, EngineCreationCount); iteration++)
            {
                var probe = await PlaybackProbe.CreateAsync();
                try
                {
                    var timing = await probe.RunAsync(() => probe.Playback.PrepareAsync(cancellationToken));
                    if (iteration == 0)
                        metrics.Add(StartupGroup, "Engine ready (first in process)", firstMeaning, timing.BlockedMilliseconds);
                    else
                        metrics.Add(StartupGroup, "Engine ready (new instance)", nextMeaning, timing.BlockedMilliseconds);
                }
                finally
                {
                    await probe.DisposeAsync();
                }
            }
        }

        async Task MeasureIterationAsync(PlaybackProbe probe, CancellationToken cancellationToken)
        {
            await MeasurePlayAsync(probe, string.Empty, "from stopped", cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasurePauseAsync(probe, string.Empty, cancellationToken);
            await Task.Delay(_shortDelay, cancellationToken);

            await MeasureResumeAsync(probe, string.Empty, cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasureSeekAsync(probe, string.Empty, cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasurePlayAsync(probe, string.Empty, "switching track while playing", cancellationToken);
            await Task.Delay(_settleDelay, cancellationToken);

            await MeasureVolumeAsync(probe, string.Empty);
            await MeasureStopAsync(probe, string.Empty, cancellationToken);
            await Task.Delay(_shortDelay, cancellationToken);
        }

        async Task MeasurePlayAsync(PlaybackProbe probe, string groupSuffix, string situation, CancellationToken cancellationToken)
        {
            var timing = await probe.RunAsync(() => probe.Playback.PlayAsync(streamUri, 0, cancellationToken));
            var playing = await probe.WaitForStateAsync(timing, state => state.IsPlaying, cancellationToken);
            var audible = await probe.WaitForStateAsync(
                timing,
                state => state.IsPlaying && state.PositionSeconds > 0,
                cancellationToken);

            metrics.Add(
                PlayGroup + groupSuffix,
                $"PlayAsync returns ({situation})",
                "Time until PlayAsync completes. The UI awaits this, so the play button feels stuck until then.",
                timing.BlockedMilliseconds);
            metrics.AddOrTimeout(
                PlayGroup + groupSuffix,
                $"Reported as playing ({situation})",
                "Time from the play command until the adapter reports IsPlaying = true.",
                playing);
            metrics.AddOrTimeout(
                PlayGroup + groupSuffix,
                $"Position starts moving ({situation})",
                "Time from the play command until the adapter reports a position above zero (audio is flowing).",
                audible);
        }

        async Task MeasurePauseAsync(PlaybackProbe probe, string groupSuffix, CancellationToken cancellationToken)
        {
            var timing = await probe.RunAsync(probe.Playback.Pause);
            var paused = await probe.WaitForStateAsync(timing, state => !state.IsPlaying, cancellationToken);

            metrics.Add(
                PauseGroup + groupSuffix,
                "Pause() blocks the UI thread",
                "How long the synchronous Pause() call holds the UI thread.",
                timing.BlockedMilliseconds);
            metrics.AddOrTimeout(
                PauseGroup + groupSuffix,
                "Reported as paused",
                "Time from Pause() until the adapter reports IsPlaying = false. The UI shows paused before this.",
                paused);
        }

        async Task MeasureResumeAsync(PlaybackProbe probe, string groupSuffix, CancellationToken cancellationToken)
        {
            var pausedPositionSeconds = probe.LastState()?.PositionSeconds ?? 0;
            var timing = await probe.RunAsync(probe.Playback.Resume);
            var playing = await probe.WaitForStateAsync(timing, state => state.IsPlaying, cancellationToken);
            var moving = await probe.WaitForStateAsync(
                timing,
                state => state.IsPlaying && state.PositionSeconds > pausedPositionSeconds,
                cancellationToken);

            metrics.Add(
                ResumeGroup + groupSuffix,
                "Resume() blocks the UI thread",
                "How long the synchronous Resume() call holds the UI thread.",
                timing.BlockedMilliseconds);
            metrics.AddOrTimeout(
                ResumeGroup + groupSuffix,
                "Reported as playing",
                "Time from Resume() until the adapter reports IsPlaying = true.",
                playing);
            metrics.AddOrTimeout(
                ResumeGroup + groupSuffix,
                "Position moves past the paused point",
                "Time from Resume() until the reported position advances beyond where it was paused.",
                moving);
        }

        async Task MeasureSeekAsync(PlaybackProbe probe, string groupSuffix, CancellationToken cancellationToken)
        {
            var timing = await probe.RunAsync(() => probe.Playback.Seek(SeekTargetSeconds));
            var reached = await probe.WaitForStateAsync(
                timing,
                state => Math.Abs(state.PositionSeconds - SeekTargetSeconds) <= SeekToleranceSeconds,
                cancellationToken);

            metrics.Add(
                SeekGroup + groupSuffix,
                "Seek() blocks the UI thread",
                "How long the synchronous Seek() call holds the UI thread.",
                timing.BlockedMilliseconds);
            metrics.AddOrTimeout(
                SeekGroup + groupSuffix,
                "Position reflects the new point",
                "Time from Seek() until a reported position is within one second of the target.",
                reached);
        }

        async Task MeasureVolumeAsync(PlaybackProbe probe, string groupSuffix)
        {
            var timing = await probe.RunAsync(() => probe.Playback.SetVolume(0.5));

            metrics.Add(
                StopGroup + groupSuffix,
                "SetVolume() blocks the UI thread",
                "How long the synchronous SetVolume() call holds the UI thread.",
                timing.BlockedMilliseconds);
        }

        async Task MeasureStopAsync(PlaybackProbe probe, string groupSuffix, CancellationToken cancellationToken)
        {
            var timing = await probe.RunAsync(probe.Playback.Stop);
            var stopped = await probe.WaitForStateAsync(timing, state => !state.IsPlaying, cancellationToken);

            metrics.Add(
                StopGroup + groupSuffix,
                "Stop() blocks the UI thread",
                "How long the synchronous Stop() call holds the UI thread.",
                timing.BlockedMilliseconds);
            metrics.AddOrTimeout(
                StopGroup + groupSuffix,
                "Reported as stopped",
                "Time from Stop() until the adapter reports IsPlaying = false.",
                stopped);
        }
    }
}
