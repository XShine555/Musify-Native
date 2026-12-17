using Android.Media.Session;

namespace Musify.Native.Platforms.Android
{
    public sealed class MediaSessionCallback : MediaSession.Callback
    {
        readonly Action _onPlay;

        readonly Action _onPause;

        readonly Action _onNext;

        readonly Action _onPrevious;

        readonly Action<long> _onSeek;

        public MediaSessionCallback(Action onPlay, Action onPause, Action onNext, Action onPrevious, Action<long> onSeek)
        {
            _onPlay = onPlay;
            _onPause = onPause;
            _onNext = onNext;
            _onPrevious = onPrevious;
            _onSeek = onSeek;
        }

        public override void OnPlay() => _onPlay();

        public override void OnPause() => _onPause();

        public override void OnSkipToNext() => _onNext();

        public override void OnSkipToPrevious() => _onPrevious();

        public override void OnSeekTo(long pos) => _onSeek(pos);
    }
}
