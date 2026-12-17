using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Hub
{
    public interface IPlayBackPresence
    {
        bool IsConnected { get; }

        event Action? ConnectionChanged;

        event Action? DevicesChanged;

        event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        event Action<long>? QueueChanged;

        Task RunAsync(CancellationToken cancellationToken);
    }
}
