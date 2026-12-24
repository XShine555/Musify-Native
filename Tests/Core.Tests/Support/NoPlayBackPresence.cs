using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack.Hub;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class NoPlayBackPresence : IPlayBackPresence
    {
        public bool IsConnected => false;

        public event Action? ConnectionChanged
        {
            add { }
            remove { }
        }

        public event Action? DevicesChanged
        {
            add { }
            remove { }
        }

        public event Action<PlayBackSnapshot>? QueueSnapshotReceived
        {
            add { }
            remove { }
        }

        public event Action<long>? QueueChanged
        {
            add { }
            remove { }
        }

        public Task RunAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
