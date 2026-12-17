using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Services
{
    public static class PlayBackDeviceIdentityFactory
    {
        const int MaximumDeviceNameLength = 100;

        const string FallbackDeviceName = "Musify";

        public static PlayBackDeviceIdentity Create(ILoggerFactory loggerFactory)
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Musify",
                "device-id.txt");
            var store = new PlayBackDeviceIdStore(path, loggerFactory.CreateLogger<PlayBackDeviceIdStore>());

#if ANDROID
            var name = Android.OS.Build.Model;
            var type = PlayBackDeviceType.Mobile;
#else
            var name = Environment.MachineName;
            var type = PlayBackDeviceType.Desktop;
#endif

            return new PlayBackDeviceIdentity(store.LoadOrCreate(), NormalizeName(name), type);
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
