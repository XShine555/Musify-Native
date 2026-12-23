using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.PlayBack.Audio;

namespace Musify.Native.Core.Tests.PlayBack.Audio
{
    public sealed class FileAudioPreferencesStoreTests : IDisposable
    {
        readonly string _directory = Path.Combine(Path.GetTempPath(), "musify-audio-" + Guid.NewGuid().ToString("N"));

        readonly FakeTimeProvider _time = new FakeTimeProvider();

        string PreferencesPath => Path.Combine(_directory, "audio-preferences.json");

        public void Dispose()
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public void TheDefaultsAreUsedWithoutAStoredFile()
        {
            using var store = CreateStore();

            Assert.Equal(AudioPreferences.Default, store.Load());
        }

        [Fact]
        public void TheLastChoiceIsRestoredOnTheNextLaunch()
        {
            using (var store = CreateStore())
            {
                store.Save(new AudioPreferences(0.2, IsMuted: false));
                store.Save(new AudioPreferences(0.4, IsMuted: true));
            }

            using var next = CreateStore();

            Assert.Equal(new AudioPreferences(0.4, IsMuted: true), next.Load());
        }

        [Fact]
        public void DraggingTheVolumeWritesOnceItSettles()
        {
            using var store = CreateStore();

            store.Save(new AudioPreferences(0.2, IsMuted: false));
            store.Save(new AudioPreferences(0.3, IsMuted: false));
            Assert.False(File.Exists(PreferencesPath));

            _time.Advance(TimeSpan.FromMilliseconds(500));

            Assert.Equal(0.3, store.Load().Volume);
        }

        [Fact]
        public void AnUnreadableFileFallsBackToTheDefaults()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(PreferencesPath, "not json");
            using var store = CreateStore();

            Assert.Equal(AudioPreferences.Default, store.Load());
        }

        [Fact]
        public void AVolumeOutsideTheRangeIsClamped()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(PreferencesPath, """{"Volume":7,"IsMuted":false}""");
            using var store = CreateStore();

            Assert.Equal(1, store.Load().Volume);
        }

        FileAudioPreferencesStore CreateStore() =>
            new FileAudioPreferencesStore(PreferencesPath, _time, NullLogger<FileAudioPreferencesStore>.Instance);
    }
}
