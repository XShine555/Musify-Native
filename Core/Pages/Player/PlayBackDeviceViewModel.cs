using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.Pages.Player
{
    public sealed record PlayBackDeviceViewModel(Guid Id, string Name, string Detail, PlayBackDeviceType Type)
    {
        public string Icon => Type switch
        {
            PlayBackDeviceType.Web => "DeviceWeb",
            PlayBackDeviceType.Desktop => "DeviceComputer",
            PlayBackDeviceType.Mobile => "DevicePhone",
            _ => "Monitor"
        };
    }
}
