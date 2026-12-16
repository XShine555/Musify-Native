using Musify.Native.Core.Models.Playback;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestDevice
    {
        public static PlaybackDeviceIdentity Create() =>
            new PlaybackDeviceIdentity(Guid.NewGuid(), "Test desktop", PlaybackDeviceType.Desktop);
    }
}
