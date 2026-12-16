using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Playback;

namespace Musify.Native.Services
{
    public static class PlaybackDeviceIdentityFactory
    {
        const int MaximumDeviceNameLength = 100;

        const string FallbackDeviceName = "Musify";

        public static PlaybackDeviceIdentity Create(ILoggerFactory loggerFactory)
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Musify",
                "device-id.txt");
            var store = new PlaybackDeviceIdStore(path, loggerFactory.CreateLogger<PlaybackDeviceIdStore>());

#if ANDROID
            var name = Android.OS.Build.Model;
            var type = PlaybackDeviceType.Mobile;
#else
            var name = Environment.MachineName;
            var type = PlaybackDeviceType.Desktop;
#endif

            return new PlaybackDeviceIdentity(store.LoadOrCreate(), NormalizeName(name), type);
        }

        static string NormalizeName(string? name)
        {
            var trimmed = name?.Trim();

            if (string.IsNullOrEmpty(trimmed))
                return FallbackDeviceName;

            return trimmed.Length > MaximumDeviceNameLength ? trimmed[..MaximumDeviceNameLength] : trimmed;
        }
    }
}
