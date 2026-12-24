using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Services
{
    public static class PlayBackDeviceIdentityFactory
    {
        const int MaximumDeviceNameLength = 100;

        const string FallbackDeviceName = "Musify";

        public static PlayBackDeviceIdentity Create(
            PlayBackDeviceDescription device,
            ILoggerFactory loggerFactory)
        {
            var store = new PlayBackDeviceIdStore(
                AppDataPaths.DeviceId,
                loggerFactory.CreateLogger<PlayBackDeviceIdStore>());

            return new PlayBackDeviceIdentity(store.LoadOrCreate(), NormalizeName(device.Name), device.Type);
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
