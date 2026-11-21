using System;
using System.Threading;
using System.Threading.Tasks;

namespace Musify.Native.AudioBenchmarks
{
    // Plays a quiet tone and listens to this process's own audio session, so the numbers are when sound starts and stops, not when
    // libvlc says it did. This is the closest thing to what a person hears.
    sealed class AudibleBenchmarkSuite(MetricCollector metrics, Uri toneUri, int iterationCount)
    {
        const string Group = "Audible (this process's audio session)";

        static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(1500);

        static readonly TimeSpan _dieOutDelay = TimeSpan.FromMilliseconds(1500);

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            using var meter = new SessionPeakMeter();
            meter.Start();

            var probe = await PlaybackProbe.CreateAsync();
            try
            {
                await probe.Playback.PrepareAsync(cancellationToken);
                for (var iteration = 0; iteration < iterationCount; iteration++)
                {
                    await MeasureIterationAsync(probe, meter, cancellationToken);
                }
            }
            finally
            {
                await probe.DisposeAsync();
                Console.WriteLine($"Audio session meter: {meter.Describe()}");
            }
        }

        async Task MeasureIterationAsync(PlaybackProbe probe, SessionPeakMeter meter, CancellationToken cancellationToken)
        {
            var play = await probe.RunAsync(() => probe.Playback.PlayAsync(toneUri, 0, cancellationToken));
            metrics.AddOrTimeout(
                Group,
                "Sound starts after Play",
                "Time from the play command until sound is rendered by the output device.",
                await meter.WaitForSoundAsync(play, cancellationToken));
            await Task.Delay(_settleDelay, cancellationToken);

            var pause = await probe.RunAsync(probe.Playback.Pause);
            await Task.Delay(_dieOutDelay, cancellationToken);
            metrics.Add(
                Group,
                "Sound stops after Pause",
                "Time from Pause() until the last sound is rendered. This is what you hear after pressing pause.",
                meter.MillisecondsUntilLastSound(pause));

            var resume = await probe.RunAsync(probe.Playback.Resume);
            metrics.AddOrTimeout(
                Group,
                "Sound starts after Resume",
                "Time from Resume() until sound is rendered again.",
                await meter.WaitForSoundAsync(resume, cancellationToken));
            await Task.Delay(_settleDelay, cancellationToken);

            var stop = await probe.RunAsync(probe.Playback.Stop);
            await Task.Delay(_dieOutDelay, cancellationToken);
            metrics.Add(
                Group,
                "Sound stops after Stop",
                "Time from Stop() until the last sound is rendered.",
                meter.MillisecondsUntilLastSound(stop));
        }
    }
}
