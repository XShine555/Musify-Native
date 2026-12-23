using Musify.Native.Core.PlayBack.Audio;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.PlayBack.Audio
{
    public sealed class VolumeControlTests : IDisposable
    {
        readonly RecordingMediaPlayBack _engine = new RecordingMediaPlayBack();

        readonly MemoryAudioPreferencesStore _preferences = new MemoryAudioPreferencesStore();

        public void Dispose() => _engine.Dispose();

        [Fact]
        public void MutingSilencesTheEngineAndKeepsTheChosenVolume()
        {
            var volume = CreateControl();
            volume.Volume = 0.6;

            volume.ToggleMute();

            Assert.True(volume.IsMuted);
            Assert.Equal(0.6, volume.Volume);
            Assert.Equal(0, volume.VolumeLevel);
            Assert.Equal(0, _engine.Volumes[^1]);
        }

        [Fact]
        public void UnmutingRestoresTheChosenVolume()
        {
            var volume = CreateControl();
            volume.Volume = 0.6;
            volume.ToggleMute();

            volume.ToggleMute();

            Assert.False(volume.IsMuted);
            Assert.Equal(0.6, volume.VolumeLevel);
            Assert.Equal(0.6, _engine.Volumes[^1]);
        }

        [Fact]
        public void RaisingTheVolumeLevelWhileMutedUnmutes()
        {
            var volume = CreateControl();
            volume.ToggleMute();

            volume.VolumeLevel = 0.3;

            Assert.False(volume.IsMuted);
            Assert.Equal(0.3, volume.Volume);
            Assert.Equal(0.3, _engine.Volumes[^1]);
        }

        [Fact]
        public void TheChosenVolumeAndMuteAreRemembered()
        {
            var volume = CreateControl();

            volume.Volume = 0.6;
            volume.ToggleMute();

            Assert.Equal(new AudioPreferences(0.6, IsMuted: true), _preferences.Current);
        }

        [Fact]
        public void ChangingTheVolumeWhileMutedKeepsTheEngineSilent()
        {
            var volume = CreateControl();
            volume.ToggleMute();

            volume.Volume = 0.8;

            Assert.True(volume.IsMuted);
            Assert.Equal(0, _engine.Volumes[^1]);
        }

        [Fact]
        public void TheVolumeIsClampedAndForwardedOnlyWhenItChanges()
        {
            var volume = CreateControl();

            volume.Volume = 0.5;
            volume.Volume = 0.5;
            volume.Volume = 2;
            volume.Volume = -3;

            Assert.Equal(new double[] { 1, 0.5, 1, 0 }, _engine.Volumes);
            Assert.Equal(0, volume.Volume);
        }

        [Fact]
        public void TheStoredChoiceIsAppliedAtStartup()
        {
            var preferences = new MemoryAudioPreferencesStore(new AudioPreferences(0.4, IsMuted: true));

            var volume = new VolumeControl(_engine, preferences);

            Assert.True(volume.IsMuted);
            Assert.Equal(0.4, volume.Volume);
            Assert.Equal(new double[] { 0 }, _engine.Volumes);
        }

        VolumeControl CreateControl() => new VolumeControl(_engine, _preferences);
    }
}
