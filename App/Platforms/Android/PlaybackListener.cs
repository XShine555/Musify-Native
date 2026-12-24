using AndroidX.Media3.Common;

namespace Musify.Native.Platforms.Android
{
    public sealed class PlaybackListener(
        Action<int> onStateChanged,
        Action onProgressChanged,
        Action<PlaybackException> onFailed) : PlayerListener
    {
        public override void OnPlaybackStateChanged(int playbackState) => onStateChanged(playbackState);

        public override void OnPlayWhenReadyChanged(bool playWhenReady, int reason) => onProgressChanged();

        public override void OnPlaybackSuppressionReasonChanged(int playbackSuppressionReason) => onProgressChanged();

        public override void OnPositionDiscontinuity(
            PlayerPositionInfo? oldPosition,
            PlayerPositionInfo? newPosition,
            int reason) => onProgressChanged();

        public override void OnPlayerError(PlaybackException? error)
        {
            if (error != null)
                onFailed(error);
        }
    }
}
