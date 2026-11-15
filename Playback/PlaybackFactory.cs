namespace Native.Playback;

public static class PlaybackFactory
{
    public static IMediaPlayback Create()
    {
#if ANDROID
        return new AndroidMediaPlayback();
#else
        return new VlcMediaPlayback();
#endif
    }
}
