using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.PlayBack.Hub
{
    // Keeps this device listed as online for the signed-in user and reports what the playback hub announces.
    // Events may be raised on any thread.
    public interface IPlayBackPresence
    {
        // True while the hub connection is up. False while connecting, reconnecting or signed out.
        bool IsConnected { get; }

        event Action? ConnectionChanged;

        event Action? DevicesChanged;

        // The full queue the hub sends when the connection is established.
        event Action<PlayBackSnapshot>? QueueSnapshotReceived;

        // The version of the queue after another client changed it.
        event Action<long>? QueueChanged;

        Task RunAsync(CancellationToken cancellationToken);
    }
}
