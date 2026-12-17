using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Hub;

namespace Musify.Native.Core.Tests.Support
{
    // A presence the test drives by hand; RunAsync only waits for cancellation.
    public sealed class FakePlayBackPresence : IPlayBackPresence
    {
        public bool IsConnected { get; private set; }

        public event Action? ConnectionChanged;

        public event Action? DevicesChanged;

        public event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        public event Action<long>? QueueChanged;

        public void SetConnected(bool isConnected)
        {
            IsConnected = isConnected;
            ConnectionChanged?.Invoke();
        }

        public void RaiseDevicesChanged() => DevicesChanged?.Invoke();

        public void RaiseQueueSnapshot(PlayBackSnapshot snapshot) => QueueSnapshotReceived?.Invoke(snapshot);

        public void RaiseQueueChanged(long version) => QueueChanged?.Invoke(version);

        public Task RunAsync(CancellationToken cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);
    }
}
