namespace Musify.Native.Core.PlayBack.MediaSession
{
    public interface IMediaSessionPresenter
    {
        event Action? PlayRequested;

        event Action? PauseRequested;

        event Action? NextRequested;

        event Action? PreviousRequested;

        event Action<double>? SeekRequested;

        void Show(MediaSessionState state);

        void Hide();
    }
}
