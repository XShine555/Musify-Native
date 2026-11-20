namespace Musify.Native.Core.PlayBack
{
    // Keeps this device listed as online for the signed-in user and reports when the device list changes.
    public interface IPlaybackPresence
    {
        event Action? DevicesChanged;

        Task RunAsync(CancellationToken cancellationToken);
    }
}
