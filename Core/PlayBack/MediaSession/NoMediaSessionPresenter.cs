namespace Musify.Native.Core.PlayBack.MediaSession
{
    public sealed class NoMediaSessionPresenter : IMediaSessionPresenter
    {
        public event Action? PlayRequested
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action? PauseRequested
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action? NextRequested
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action? PreviousRequested
        {
            add
            {
            }
            remove
            {
            }
        }

        public event Action<double>? SeekRequested
        {
            add
            {
            }
            remove
            {
            }
        }

        public void Show(MediaSessionState state)
        {
        }

        public void Hide()
        {
        }
    }
}
