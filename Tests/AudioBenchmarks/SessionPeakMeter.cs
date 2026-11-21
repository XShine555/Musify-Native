using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

namespace Musify.Native.AudioBenchmarks
{
    // Reads the level of this process's own audio session in the Windows mixer, so music playing in other apps cannot
    // disturb the numbers. The level is what the audio engine is rendering for libvlc right now, which includes
    // whatever libvlc had already buffered when it was told to pause. It does not include the device or the headset
    // after the engine, so a wireless headset adds its own delay on top.
    sealed class SessionPeakMeter : IDisposable
    {
        const float AudiblePeakThreshold = 0.01f;

        static readonly TimeSpan _waitTimeout = TimeSpan.FromSeconds(5);

        static readonly TimeSpan _sessionSearchInterval = TimeSpan.FromMilliseconds(20);

        readonly List<long> _audibleTimestamps = [];

        readonly Lock _gate = new();

        readonly Thread _thread;

        volatile bool _isStopping;

        int _readCount;

        float _maxPeak;

        bool _hasFoundSession;

        public SessionPeakMeter()
        {
            _thread = new Thread(ReadLoop) { IsBackground = true, Name = "Audio session peak meter" };
        }

        public void Start() => _thread.Start();

        // Milliseconds from the command to the first loud reading after it, or null if nothing became audible.
        public async Task<double?> WaitForSoundAsync(CommandTiming command, CancellationToken cancellationToken)
        {
            var deadline = TimeProvider.System.GetTimestamp()
                + (long)(_waitTimeout.TotalSeconds * TimeProvider.System.TimestampFrequency);
            while (TimeProvider.System.GetTimestamp() < deadline)
            {
                var first = FindFirstAfter(command.StartTimestamp);
                if (first.HasValue)
                    return TimeProvider.System.GetElapsedTime(command.StartTimestamp, first.Value).TotalMilliseconds;

                await Task.Delay(TimeSpan.FromMilliseconds(2), cancellationToken);
            }

            return null;
        }

        // Milliseconds from the command to the last loud reading after it. Call it after the sound has had time to die
        // out. Zero means no loud reading came after the command, so the sound was already gone.
        public double MillisecondsUntilLastSound(CommandTiming command)
        {
            lock (_gate)
            {
                var last = command.StartTimestamp;
                foreach (var timestamp in _audibleTimestamps)
                {
                    if (timestamp > last)
                        last = timestamp;
                }

                return TimeProvider.System.GetElapsedTime(command.StartTimestamp, last).TotalMilliseconds;
            }
        }

        public string Describe()
        {
            lock (_gate)
                return $"{_readCount} readings, loudest peak {_maxPeak:0.000}, session found: {_hasFoundSession}";
        }

        long? FindFirstAfter(long sinceTimestamp)
        {
            lock (_gate)
            {
                foreach (var timestamp in _audibleTimestamps)
                {
                    if (timestamp >= sinceTimestamp)
                        return timestamp;
                }
            }

            return null;
        }

        void ReadLoop()
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
            AudioSessionControl? session = null;
            var nextSearch = 0L;
            while (!_isStopping)
            {
                if (session == null)
                {
                    if (TimeProvider.System.GetTimestamp() >= nextSearch)
                    {
                        session = FindOwnSession(device);
                        nextSearch = TimeProvider.System.GetTimestamp()
                            + (long)(_sessionSearchInterval.TotalSeconds * TimeProvider.System.TimestampFrequency);
                    }

                    Thread.Sleep(1);
                    continue;
                }

                try
                {
                    Record(session.AudioMeterInformation.MasterPeakValue);
                }
                catch (COMException)
                {
                    // The session ends when libvlc closes its audio stream. A new one is searched for on the next play.
                    session = null;
                    continue;
                }

                Thread.Sleep(1);
            }
        }

        AudioSessionControl? FindOwnSession(MMDevice device)
        {
            device.AudioSessionManager.RefreshSessions();
            var sessions = device.AudioSessionManager.Sessions;
            for (var index = 0; index < sessions.Count; index++)
            {
                var session = sessions[index];
                if (session.GetProcessID != Environment.ProcessId)
                    continue;

                // Windows remembers volume and mute per application, and a host that was muted once plays silently.
                session.SimpleAudioVolume.Mute = false;
                session.SimpleAudioVolume.Volume = 1;
                lock (_gate)
                    _hasFoundSession = true;

                return session;
            }

            return null;
        }

        void Record(float peak)
        {
            var timestamp = TimeProvider.System.GetTimestamp();
            lock (_gate)
            {
                _readCount++;
                _maxPeak = Math.Max(_maxPeak, peak);
                if (peak >= AudiblePeakThreshold)
                    _audibleTimestamps.Add(timestamp);
            }
        }

        public void Dispose()
        {
            _isStopping = true;
            _thread.Join();
        }
    }
}
