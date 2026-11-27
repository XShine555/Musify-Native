using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.Pages.Player
{
    public sealed record PlaybackDeviceViewModel(Guid Id, string Name, string Detail, PlaybackDeviceType Type)
    {
        public string Icon => Type switch
        {
            PlaybackDeviceType.Web => "DeviceWeb",
            PlaybackDeviceType.Desktop => "DeviceComputer",
            PlaybackDeviceType.Mobile => "DevicePhone",
            _ => "Monitor"
        };
    }
}
