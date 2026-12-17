namespace Musify.Native.Core.PlayBack.MediaSession
{
    // Shows playback in the system media controls and reports what the user does there.
    // Commands may be raised on any thread.
    public interface IMediaSessionPresenter
    {
        event Action? PlayRequested;

        event Action? PauseRequested;

        event Action? NextRequested;

        event Action? PreviousRequested;

        event Action<double>? SeekRequested;

        // Called when the state changes. The position is only sent again after a jump, such as a seek.
        void Show(MediaSessionState state);

        void Hide();
    }
}
