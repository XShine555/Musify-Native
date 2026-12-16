namespace Musify.Native.Core.Playback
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
