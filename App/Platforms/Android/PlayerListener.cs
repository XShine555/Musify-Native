using AndroidX.Media3.Common;
using AndroidX.Media3.Common.Text;

namespace Musify.Native.Platforms.Android
{
    public abstract class PlayerListener : Java.Lang.Object, IPlayerListener
    {
        public virtual void OnAudioAttributesChanged(AudioAttributes? audioAttributes)
        {
        }

        public virtual void OnAudioSessionIdChanged(int audioSessionId)
        {
        }

        public virtual void OnAvailableCommandsChanged(PlayerCommands? availableCommands)
        {
        }

        public virtual void OnCues(CueGroup? cueGroup)
        {
        }

        public virtual void OnCuesDeprecated(IList<Cue>? cues)
        {
        }

        public virtual void OnDeviceInfoChanged(DeviceInfo? deviceInfo)
        {
        }

        public virtual void OnDeviceVolumeChanged(int volume, bool muted)
        {
        }

        public virtual void OnEvents(IPlayer? player, global::AndroidX.Media3.Common.PlayerEvents? events)
        {
        }

        public virtual void OnIsLoadingChanged(bool isLoading)
        {
        }

        public virtual void OnIsPlayingChanged(bool isPlaying)
        {
        }

        public virtual void OnLoadingChanged(bool isLoading)
        {
        }

        public virtual void OnMaxSeekToPreviousPositionChanged(long maxSeekToPreviousPositionMs)
        {
        }

        public virtual void OnMediaItemTransition(MediaItem? mediaItem, int reason)
        {
        }

        public virtual void OnMediaMetadataChanged(MediaMetadata? mediaMetadata)
        {
        }

        public virtual void OnMetadata(Metadata? metadata)
        {
        }

        public virtual void OnPlaybackParametersChanged(PlaybackParameters? playbackParameters)
        {
        }

        public virtual void OnPlaybackStateChanged(int playbackState)
        {
        }

        public virtual void OnPlaybackSuppressionReasonChanged(int playbackSuppressionReason)
        {
        }

        public virtual void OnPlayerError(PlaybackException? error)
        {
        }

        public virtual void OnPlayerErrorChanged(PlaybackException? error)
        {
        }

        public virtual void OnPlayerStateChanged(bool playWhenReady, int playbackState)
        {
        }

        public virtual void OnPlaylistMetadataChanged(MediaMetadata? mediaMetadata)
        {
        }

        public virtual void OnPlayWhenReadyChanged(bool playWhenReady, int reason)
        {
        }

        public virtual void OnPositionDiscontinuity(PlayerPositionInfo? oldPosition, PlayerPositionInfo? newPosition, int reason)
        {
        }

        public virtual void OnRenderedFirstFrame()
        {
        }

        public virtual void OnRepeatModeChanged(int repeatMode)
        {
        }

        public virtual void OnSeekBackIncrementChanged(long seekBackIncrementMs)
        {
        }

        public virtual void OnSeekForwardIncrementChanged(long seekForwardIncrementMs)
        {
        }

        public virtual void OnShuffleModeEnabledChanged(bool shuffleModeEnabled)
        {
        }

        public virtual void OnSkipSilenceEnabledChanged(bool skipSilenceEnabled)
        {
        }

        public virtual void OnSurfaceSizeChanged(int width, int height)
        {
        }

        public virtual void OnTimelineChanged(Timeline? timeline, int reason)
        {
        }

        public virtual void OnTracksChanged(Tracks? tracks)
        {
        }

        public virtual void OnTrackSelectionParametersChanged(TrackSelectionParameters? parameters)
        {
        }

        public virtual void OnVideoSizeChanged(VideoSize? videoSize)
        {
        }

        public virtual void OnVolumeChanged(float volume)
        {
        }
    }
}
