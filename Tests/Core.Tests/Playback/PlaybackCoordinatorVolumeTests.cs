namespace Musify.Native.Core.Tests.Playback
{
    public sealed class PlaybackCoordinatorVolumeTests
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
            Assert.Equal(0, rig.Playback.Volumes[^1]);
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
            Assert.Equal(0.6, rig.Playback.Volumes[^1]);
        }

        [Fact]
        public async Task RaisingTheVolumeLevelWhileMutedUnmutes()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.ToggleMute();

            rig.Coordinator.VolumeLevel = 0.3;

            Assert.False(rig.Coordinator.IsMuted);
            Assert.Equal(0.3, rig.Coordinator.Volume);
            Assert.Equal(0.3, rig.Playback.Volumes[^1]);
        }

        [Fact]
        public async Task ChangingTheVolumeWhileMutedKeepsTheEngineSilent()
        {
            await using var rig = CoordinatorRig.Create(signedIn: true, queueHandler: null, dispatcher: null, server: null);
            rig.Coordinator.ToggleMute();

            rig.Coordinator.Volume = 0.8;

            Assert.True(rig.Coordinator.IsMuted);
            Assert.Equal(0, rig.Playback.Volumes[^1]);
        }
    }
}
