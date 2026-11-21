using System;
using System.Threading;
using System.Threading.Tasks;
using LibVLCSharp.Shared;

namespace Musify.Native.AudioBenchmarks
{
    // Drives libvlc directly with no adapter and no UI thread. Comparing it with the adapter numbers shows whether a
    // delay comes from libvlc itself or from what the adapter adds on top.
    sealed class RawLibVlcBenchmarkSuite(MetricCollector metrics, Uri streamUri, int iterationCount)
    {
        const string Group = "Raw libvlc (no adapter)";

        static readonly TimeSpan _waitTimeout = TimeSpan.FromSeconds(5);

        static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(1500);

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            await Task.Run(() => Run(cancellationToken), cancellationToken);
        }

        void Run(CancellationToken cancellationToken)
        {
            LibVLCSharp.Shared.Core.Initialize();
            using var library = new LibVLC("--no-video", "--quiet");
            using var player = new MediaPlayer(library);

            var playingStamp = 0L;
            var pausedStamp = 0L;
            player.Playing += (_, _) => Interlocked.Exchange(ref playingStamp, TimeProvider.System.GetTimestamp());
            player.Paused += (_, _) => Interlocked.Exchange(ref pausedStamp, TimeProvider.System.GetTimestamp());

            for (var iteration = 0; iteration < iterationCount; iteration++)
            {
                MeasureIteration(player, library, () => Interlocked.Read(ref playingStamp), () => Interlocked.Read(ref pausedStamp), cancellationToken);
            }
        }

        void MeasureIteration(
            MediaPlayer player,
            LibVLC library,
            Func<long> readPlayingStamp,
            Func<long> readPausedStamp,
            CancellationToken cancellationToken)
        {
            player.Stop();

            using var media = new Media(library, streamUri);
            media.AddOption(":no-video");

            var playStart = TimeProvider.System.GetTimestamp();
            player.Play(media);
            var playing = WaitFor(() => readPlayingStamp() >= playStart);
            var audible = WaitFor(() => player.Time > 0);
            AddElapsed("Play() until Playing event", "Raw libvlc: Play() until the Playing event fires.", playStart, playing ? readPlayingStamp() : null);
            AddElapsed("Play() until position above zero", "Raw libvlc: Play() until the position starts moving.", playStart, audible ? TimeProvider.System.GetTimestamp() : null);

            cancellationToken.WaitHandle.WaitOne(_settleDelay);

            var pauseStart = TimeProvider.System.GetTimestamp();
            player.SetPause(true);
            var pauseReturned = TimeProvider.System.GetTimestamp();
            var paused = WaitFor(() => readPausedStamp() >= pauseStart);
            metrics.Add(Group, "SetPause(true) call", "Raw libvlc: how long the SetPause(true) call itself takes.", TimeProvider.System.GetElapsedTime(pauseStart, pauseReturned).TotalMilliseconds);
            AddElapsed("SetPause(true) until Paused event", "Raw libvlc: SetPause(true) until the Paused event fires.", pauseStart, paused ? readPausedStamp() : null);

            cancellationToken.WaitHandle.WaitOne(_settleDelay / 3);

            var resumeStart = TimeProvider.System.GetTimestamp();
            player.SetPause(false);
            var resumed = WaitFor(() => readPlayingStamp() >= resumeStart);
            AddElapsed("SetPause(false) until Playing event", "Raw libvlc: SetPause(false) until the Playing event fires.", resumeStart, resumed ? readPlayingStamp() : null);

            cancellationToken.WaitHandle.WaitOne(_settleDelay / 3);
        }

        void AddElapsed(string name, string meaning, long startTimestamp, long? endTimestamp)
        {
            if (endTimestamp.HasValue)
                metrics.Add(Group, name, meaning, TimeProvider.System.GetElapsedTime(startTimestamp, endTimestamp.Value).TotalMilliseconds);
            else
                metrics.AddTimeout(Group, name, meaning);
        }

        static bool WaitFor(Func<bool> condition)
            => SpinWait.SpinUntil(condition, _waitTimeout);
    }
}
