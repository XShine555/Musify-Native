using System.Threading.Channels;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Hub;

namespace Musify.Native.Core.Tests.Support
{
    // Stands in for the SignalR connection: records calls in order and lets a test raise hub events.
    public sealed class FakePlayBackHubConnection : IPlayBackHubConnection
    {
        readonly Channel<string> _calls = Channel.CreateUnbounded<string>();

        public int StartFailures { get; set; }

        public bool RejectHeartbeats { get; set; }

        public List<string> History { get; } = [];

        public List<RegisterPlayBackDeviceRequest> Registrations { get; } = [];

        public event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        public event Action<long>? QueueChanged;

        public event Action? DevicesChanged;

        public event Action? Reconnecting;

        public event Action? Reconnected;

        public event Action<Exception?>? Closed;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            Record("Start");

            if (StartFailures > 0)
            {
                StartFailures--;

                throw new HttpRequestException("The hub is unreachable.");
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            Record("Stop");

            return Task.CompletedTask;
        }

        public Task RegisterDeviceAsync(RegisterPlayBackDeviceRequest request, CancellationToken cancellationToken)
        {
            Registrations.Add(request);
            Record("Register");

            return Task.CompletedTask;
        }

        public Task HeartbeatAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            Record("Heartbeat");

            return RejectHeartbeats ? Task.FromException(new InvalidOperationException("Unknown device.")) : Task.CompletedTask;
        }

        public Task UnregisterDeviceAsync(Guid deviceId, CancellationToken cancellationToken)
        {
            Record("Unregister");

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public void RaiseQueueSnapshot(PlayBackSnapshot snapshot) => QueueSnapshotReceived?.Invoke(snapshot);

        public void RaiseQueueChanged(long version) => QueueChanged?.Invoke(version);

        public void RaiseDevicesChanged() => DevicesChanged?.Invoke();

        public void RaiseReconnecting() => Reconnecting?.Invoke();

        public void RaiseReconnected() => Reconnected?.Invoke();

        public void RaiseClosed(Exception? exception) => Closed?.Invoke(exception);

        public async Task WaitForCallAsync(string call, CancellationToken cancellationToken)
        {
            while (await _calls.Reader.ReadAsync(cancellationToken) != call)
            {
            }
        }

        void Record(string call)
        {
            lock (History)
                History.Add(call);

            _calls.Writer.TryWrite(call);
        }
    }
}
