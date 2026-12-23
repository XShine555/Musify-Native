using Musify.Native.Core.PlayBack.Audio;

namespace Musify.Native.Core.Tests.PlayBack
{
    public sealed class PlayBackCoordinatorVolumeTests
    {
        [Fact]
        public async Task MutingSilencesTheEngineAndKeepsTheChosenVolume()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.Volume = 0.6;

            rig.Coordinator.ToggleMute();

            Assert.True(rig.Coordinator.IsMuted);
            Assert.Equal(0.6, rig.Coordinator.Volume);
            Assert.Equal(0, rig.Coordinator.VolumeLevel);
            Assert.Equal(0, rig.PlayBack.Volumes[^1]);
        }

        [Fact]
        public async Task UnmutingRestoresTheChosenVolume()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.Volume = 0.6;
            rig.Coordinator.ToggleMute();

            rig.Coordinator.ToggleMute();

            Assert.False(rig.Coordinator.IsMuted);
            Assert.Equal(0.6, rig.Coordinator.VolumeLevel);
            Assert.Equal(0.6, rig.PlayBack.Volumes[^1]);
        }

        [Fact]
        public async Task RaisingTheVolumeLevelWhileMutedUnmutes()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.ToggleMute();

            rig.Coordinator.VolumeLevel = 0.3;

            Assert.False(rig.Coordinator.IsMuted);
            Assert.Equal(0.3, rig.Coordinator.Volume);
            Assert.Equal(0.3, rig.PlayBack.Volumes[^1]);
        }

        [Fact]
        public async Task TheChosenVolumeAndMuteAreRemembered()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);

            rig.Coordinator.Volume = 0.6;
            rig.Coordinator.ToggleMute();

            Assert.Equal(new AudioPreferences(0.6, IsMuted: true), rig.Harness.AudioPreferences.Current);
        }

        [Fact]
        public async Task ChangingTheVolumeWhileMutedKeepsTheEngineSilent()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.ToggleMute();

            rig.Coordinator.Volume = 0.8;

            Assert.True(rig.Coordinator.IsMuted);
            Assert.Equal(0, rig.PlayBack.Volumes[^1]);
        }
    }
}
