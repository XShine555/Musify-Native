namespace Musify.Native.Core.PlayBack
{
    public sealed class NoPlaybackPresence : IPlaybackPresence
    {
        public event Action? DevicesChanged
        {
            add
            {
            }
            remove
            {
            }
        }

        public Task RunAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
