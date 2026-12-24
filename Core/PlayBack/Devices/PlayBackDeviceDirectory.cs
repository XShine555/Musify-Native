using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.PlayBack.Devices
{
    public sealed partial class PlayBackDeviceDirectory(Guid ownDeviceId) : ObservableObject
    {
        IReadOnlyList<PlayBackDevice> _devices = [];

        bool _isLoaded;

        Guid? _activeDeviceId;

        public BatchedObservableCollection<PlayBackDeviceViewModel> OtherDevices { get; } = [];

        public bool HasOtherDevices => OtherDevices.Count > 0;

        [ObservableProperty]
        public partial bool HasActiveDevice { get; private set; }

        [ObservableProperty]
        public partial string ActiveDeviceName { get; private set; } = UiText.NoActiveDevice;

        [ObservableProperty]
        public partial string ActiveDeviceDetail { get; private set; } = string.Empty;

        public bool IsKnownOffline(Guid deviceId) => _isLoaded && _devices.All(device => device.Id != deviceId);

        public void ShowDevices(IReadOnlyList<PlayBackDevice> devices, Guid? activeDeviceId)
        {
            _isLoaded = true;
            _devices = devices;
            ShowActiveDevice(activeDeviceId);
        }

        public void Reset()
        {
            _isLoaded = false;
            _devices = [];
            ShowActiveDevice(activeDeviceId: null);
        }

        public void ShowActiveDevice(Guid? activeDeviceId)
        {
            _activeDeviceId = activeDeviceId;

            var activeDevice = _devices.FirstOrDefault(device => device.Id == activeDeviceId);
            HasActiveDevice = activeDevice != null;
            ActiveDeviceName = activeDevice != null ? DescribeName(activeDevice) : UiText.NoActiveDevice;
            ActiveDeviceDetail = activeDevice != null ? DescribeDetail(activeDevice) : string.Empty;
            ShowOtherDevices();
        }

        void ShowOtherDevices()
        {
            var otherDevices = _devices
                .Where(device => device.Id != _activeDeviceId)
                .Select(device => new PlayBackDeviceViewModel(
                    device.Id,
                    DescribeName(device),
                    DescribeDetail(device),
                    device.Type))
                .ToArray();
            if (OtherDevices.SequenceEqual(otherDevices))
                return;

            OtherDevices.ReplaceAll(otherDevices);
            OnPropertyChanged(nameof(HasOtherDevices));
        }

        string DescribeName(PlayBackDevice device) => device.Id == ownDeviceId ? UiText.ThisDevice : device.Name;

        string DescribeDetail(PlayBackDevice device) =>
            device.Id == ownDeviceId ? device.Name : DescribeType(device.Type);

        static string DescribeType(PlayBackDeviceType type) => type switch
        {
            PlayBackDeviceType.Web => UiText.WebPlayer,
            PlayBackDeviceType.Desktop => UiText.DesktopApp,
            PlayBackDeviceType.Mobile => UiText.MobileApp,
            _ => string.Empty
        };
    }
}
