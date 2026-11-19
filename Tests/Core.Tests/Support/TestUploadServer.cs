using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class TestUploadServer : IAsyncDisposable
    {
        readonly TcpListener _listener;

        readonly Task _serveTask;

        readonly CancellationTokenSource _disposeCancellation = new CancellationTokenSource();

        public TestUploadServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            UploadUrl = $"http://127.0.0.1:{port}/upload";
            _serveTask = Task.Run(ServeAsync);
        }

        public string UploadUrl { get; }

        public int RequestCount { get; private set; }

        public TaskCompletionSource RequestStarted { get; } = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task? HoldResponse { get; set; }

        public async ValueTask DisposeAsync()
        {
            await _disposeCancellation.CancelAsync();
            _listener.Stop();

            var serveTask = _serveTask;
            try
            {
                await serveTask;
            }
            catch (SocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }

            _disposeCancellation.Dispose();
        }

        async Task ServeAsync()
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync();
                }
                catch (SocketException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                using (client)
                {
                    var stream = client.GetStream();
                    var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false,
                        bufferSize: 1024, leaveOpen: true);

                    int contentLength;
                    try
                    {
                        contentLength = await ReadHeadersAsync(reader);
                        if (contentLength > 0)
                            await ReadBodyAsync(reader, contentLength);
                    }
                    catch (IOException)
                    {
                        continue;
                    }
                    catch (SocketException)
                    {
                        continue;
                    }

                    RequestCount++;
                    RequestStarted.TrySetResult();

                    var hold = HoldResponse;

                    if (hold != null)
                    {
                        try
                        {
                            await hold.WaitAsync(_disposeCancellation.Token);
                        }
                        catch (OperationCanceledException)
                        {
                            return;
                        }
                    }

                    try
                    {
                        var response = Encoding.ASCII.GetBytes(
                            "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(response);
                    }
                    catch (IOException)
                    {
                    }
                    catch (SocketException)
                    {
                    }
                }
            }
        }

        static async Task<int> ReadHeadersAsync(StreamReader reader)
        {
            var contentLength = 0;
            var line = await reader.ReadLineAsync();

            while (line != null && line.Length > 0)
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(line.AsSpan("Content-Length:".Length).Trim(), out var length))
                    contentLength = length;

                line = await reader.ReadLineAsync();
            }

            return contentLength;
        }

        static async Task ReadBodyAsync(StreamReader reader, int contentLength)
        {
            var buffer = new char[Math.Min(contentLength, 4096)];
            var remaining = contentLength;

            while (remaining > 0)
            {
                var read = await reader
                    .ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)));
                if (read == 0)
                    throw new EndOfStreamException("The upload request ended before its content length.");
                remaining -= read;
            }
        }
    }
}
