using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Musify.Native.AudioBenchmarks
{
    // Serves a silent track and a quiet tone track over local HTTP with range support, so the player takes the same network path as production
    // without any internet latency or throttling in the numbers.
    sealed class WavTestServer : IAsyncDisposable
    {
        const int SampleRateHertz = 44100;

        const int ChannelCount = 2;

        const int BytesPerSample = 2;

        const int HeaderLength = 44;

        const int DurationSeconds = 300;

        const int ChunkLength = 64 * 1024;

        const int TonePeriodSamples = 100;

        const double ToneAmplitude = 0.9;

        const string ToneRoute = "/tone.wav";

        const int DataLength = SampleRateHertz * ChannelCount * BytesPerSample * DurationSeconds;

        const int TotalLength = HeaderLength + DataLength;

        static readonly byte[] _tonePeriod = BuildTonePeriod();

        readonly HttpListener _listener = new();

        readonly CancellationTokenSource _cancellation = new();

        readonly ConcurrentBag<Task> _requests = [];

        Task? _acceptLoop;

        public Uri StreamUri { get; private set; } = new Uri("http://127.0.0.1/");

        public Uri ToneUri { get; private set; } = new Uri("http://127.0.0.1/");

        public void Start()
        {
            var port = FindFreePort();
            StreamUri = new Uri($"http://127.0.0.1:{port}/silence.wav");
            ToneUri = new Uri($"http://127.0.0.1:{port}{ToneRoute}");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            _listener.Start();
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        static int FindFreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            return port;
        }

        async Task AcceptLoopAsync()
        {
            while (!_cancellation.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
                {
                    // The listener is closed on shutdown, which ends the accept loop.
                    return;
                }

                _requests.Add(Task.Run(() => RespondAsync(context, _cancellation.Token)));
            }
        }

        async Task RespondAsync(HttpListenerContext context, CancellationToken cancellationToken)
        {
            var response = context.Response;
            var start = 0L;
            var end = TotalLength - 1L;
            var rangeHeader = context.Request.Headers["Range"];
            var isRange = rangeHeader != null && rangeHeader.StartsWith("bytes=", StringComparison.Ordinal);
            if (isRange)
            {
                var parts = rangeHeader!["bytes=".Length..].Split('-');
                start = long.Parse(parts[0], CultureInfo.InvariantCulture);
                if (parts.Length > 1 && parts[1].Length > 0)
                    end = Math.Min(end, long.Parse(parts[1], CultureInfo.InvariantCulture));
            }

            response.StatusCode = isRange ? 206 : 200;
            response.ContentType = "audio/wav";
            response.Headers["Accept-Ranges"] = "bytes";
            response.ContentLength64 = end - start + 1;
            if (isRange)
                response.Headers["Content-Range"] = $"bytes {start}-{end}/{TotalLength}";

            try
            {
                await WriteRangeAsync(
                    response.OutputStream,
                    start,
                    end,
                    context.Request.Url?.AbsolutePath == ToneRoute,
                    cancellationToken);
                response.Close();
            }
            catch (Exception exception) when (exception is IOException or HttpListenerException or OperationCanceledException)
            {
                // The player closes the connection on every seek and stop, so a broken pipe is expected here.
                response.Abort();
            }
        }

        static async Task WriteRangeAsync(Stream output, long start, long end, bool isTone, CancellationToken cancellationToken)
        {
            var header = BuildHeader();
            var position = start;
            var chunk = new byte[ChunkLength];
            while (position <= end)
            {
                if (position < HeaderLength)
                {
                    var headerCount = (int)Math.Min(HeaderLength - position, end - position + 1);
                    await output.WriteAsync(header.AsMemory((int)position, headerCount), cancellationToken);
                    position += headerCount;
                    continue;
                }

                var count = (int)Math.Min(ChunkLength, end - position + 1);
                if (isTone)
                    FillTone(chunk, position - HeaderLength, count);

                await output.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
                position += count;
            }
        }

        // 441 Hz at 44.1 kHz repeats exactly every 100 samples, so one precomputed period serves any range request
        // and the tone stays continuous across seeks. Computing a sine per byte was too slow for a debug build.
        static void FillTone(byte[] buffer, long dataOffset, int count)
        {
            for (var index = 0; index < count; index++)
                buffer[index] = _tonePeriod[(int)((dataOffset + index) % _tonePeriod.Length)];
        }

        static byte[] BuildTonePeriod()
        {
            var period = new byte[TonePeriodSamples * ChannelCount * BytesPerSample];
            for (var sampleIndex = 0; sampleIndex < TonePeriodSamples; sampleIndex++)
            {
                var sample = (short)(ToneAmplitude * short.MaxValue * Math.Sin(2 * Math.PI * sampleIndex / TonePeriodSamples));
                for (var channel = 0; channel < ChannelCount; channel++)
                {
                    var offset = ((sampleIndex * ChannelCount) + channel) * BytesPerSample;
                    period[offset] = (byte)(sample & 0xFF);
                    period[offset + 1] = (byte)((sample >> 8) & 0xFF);
                }
            }

            return period;
        }

        static byte[] BuildHeader()
        {
            using var buffer = new MemoryStream(HeaderLength);
            using var writer = new BinaryWriter(buffer);
            writer.Write("RIFF"u8);
            writer.Write(TotalLength - 8);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)ChannelCount);
            writer.Write(SampleRateHertz);
            writer.Write(SampleRateHertz * ChannelCount * BytesPerSample);
            writer.Write((short)(ChannelCount * BytesPerSample));
            writer.Write((short)(BytesPerSample * 8));
            writer.Write("data"u8);
            writer.Write(DataLength);
            writer.Flush();

            return buffer.ToArray();
        }

        public async ValueTask DisposeAsync()
        {
            await _cancellation.CancelAsync();
            _listener.Abort();
            if (_acceptLoop != null)
#pragma warning disable VSTHRD003 // reason: _acceptLoop is started by this class and awaited only here on shutdown
                await _acceptLoop;
#pragma warning restore VSTHRD003

            await Task.WhenAll(_requests);
            _cancellation.Dispose();
        }
    }
}
