using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestDevice
    {
        public static PlayBackDeviceIdentity Create() =>
            new PlayBackDeviceIdentity(Guid.NewGuid(), "Test desktop", PlayBackDeviceType.Desktop);
    }
}
