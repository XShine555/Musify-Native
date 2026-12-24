using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Pages.Player
{
    public sealed record PlayBackDeviceViewModel(Guid Id, string Name, string Detail, PlayBackDeviceType Type)
    {
        public IconKind Icon => Type switch
        {
            PlayBackDeviceType.Web => IconKind.DeviceWeb,
            PlayBackDeviceType.Desktop => IconKind.DeviceComputer,
            PlayBackDeviceType.Mobile => IconKind.DevicePhone,
            _ => IconKind.Monitor
        };
    }
}
