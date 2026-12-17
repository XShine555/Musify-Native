using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.PlayBack;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackDeviceIdStoreTests : IDisposable
    {
        readonly string _directory = Path.Combine(Path.GetTempPath(), "musify-device-id-" + Guid.NewGuid().ToString("N"));

        string DevicePath => Path.Combine(_directory, "nested", "device-id.txt");

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public void TheSameIdIsReturnedAcrossLaunches()
        {
            var first = CreateStore().LoadOrCreate();
            var second = CreateStore().LoadOrCreate();

            Assert.NotEqual(Guid.Empty, first);
            Assert.Equal(first, second);
        }

        [Fact]
        public void AnInvalidStoredValueIsReplacedWithANewId()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevicePath)!);
            File.WriteAllText(DevicePath, "not-a-guid");

            var replaced = CreateStore().LoadOrCreate();

            Assert.NotEqual(Guid.Empty, replaced);
            Assert.Equal(replaced, CreateStore().LoadOrCreate());
        }

        [Fact]
        public void AnEmptyStoredIdIsReplaced()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevicePath)!);
            File.WriteAllText(DevicePath, Guid.Empty.ToString("D"));

            Assert.NotEqual(Guid.Empty, CreateStore().LoadOrCreate());
        }

        [Fact]
        public void AnUnwritableLocationStillYieldsAnIdForThisLaunch()
        {
            Directory.CreateDirectory(_directory);
            var blockingFile = Path.Combine(_directory, "blocked");
            File.WriteAllText(blockingFile, string.Empty);
            var store = new PlayBackDeviceIdStore(
                Path.Combine(blockingFile, "device-id.txt"),
                NullLogger<PlayBackDeviceIdStore>.Instance);

            Assert.NotEqual(Guid.Empty, store.LoadOrCreate());
        }

        PlayBackDeviceIdStore CreateStore() =>
            new PlayBackDeviceIdStore(DevicePath, NullLogger<PlayBackDeviceIdStore>.Instance);
    }
}
