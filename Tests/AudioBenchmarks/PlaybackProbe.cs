using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Playback;
using Musify.Native.Platforms.Desktop;

namespace Musify.Native.AudioBenchmarks
{
    // Observes the adapter the same way the coordinator does: commands go in from the UI thread and state comes back
    // through StateChanged on the UI thread. Every state is stamped when it arrives.
    sealed class PlaybackProbe
    {
        static readonly TimeSpan _waitTimeout = TimeSpan.FromSeconds(5);

        readonly List<ProbeEvent> _events = [];

        readonly Lock _gate = new();

        PlaybackProbe(VlcMediaPlayback playback)
        {
            Playback = playback;
            playback.StateChanged += OnStateChanged;
        }

        public VlcMediaPlayback Playback { get; }

        public static async Task<PlaybackProbe> CreateAsync()
            => await Dispatcher.UIThread.InvokeAsync(() => new PlaybackProbe(new VlcMediaPlayback(NullLogger<VlcMediaPlayback>.Instance)));

        public async Task DisposeAsync()
            => await Dispatcher.UIThread.InvokeAsync(Playback.Dispose);

        public async Task<CommandTiming> RunAsync(Action command)
            => await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var start = TimeProvider.System.GetTimestamp();
                command();

                return new CommandTiming(start, TimeProvider.System.GetTimestamp());
            });

        public async Task<CommandTiming> RunAsync(Func<Task> command)
            => await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var start = TimeProvider.System.GetTimestamp();
                await command();

                return new CommandTiming(start, TimeProvider.System.GetTimestamp());
            });

        // Returns the milliseconds from the command start to the first state that matches, or null on timeout.
        public async Task<double?> WaitForStateAsync(
            CommandTiming command,
            Func<MediaPlaybackState, bool> predicate,
            CancellationToken cancellationToken)
        {
            var deadline = TimeProvider.System.GetTimestamp() + (long)(_waitTimeout.TotalSeconds * TimeProvider.System.TimestampFrequency);
            while (TimeProvider.System.GetTimestamp() < deadline)
            {
                var match = FindState(command.StartTimestamp, predicate);
                if (match != null)
                    return TimeProvider.System.GetElapsedTime(command.StartTimestamp, match.Timestamp).TotalMilliseconds;

                await Task.Delay(TimeSpan.FromMilliseconds(2), cancellationToken);
            }

            return null;
        }

        public MediaPlaybackState? LastState()
        {
            lock (_gate)
                return _events.Count == 0 ? null : _events[^1].State;
        }

        ProbeEvent? FindState(long sinceTimestamp, Func<MediaPlaybackState, bool> predicate)
        {
            lock (_gate)
            {
                foreach (var probeEvent in _events)
                {
                    if (probeEvent.Timestamp >= sinceTimestamp && predicate(probeEvent.State))
                        return probeEvent;
                }
            }

            return null;
        }

        void OnStateChanged(MediaPlaybackState state)
        {
            var probeEvent = new ProbeEvent(TimeProvider.System.GetTimestamp(), state);
            lock (_gate)
                _events.Add(probeEvent);
        }
    }
}
