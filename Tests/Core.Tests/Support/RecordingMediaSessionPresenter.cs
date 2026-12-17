using Musify.Native.Core.PlayBack.MediaSession;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class RecordingMediaSessionPresenter : IMediaSessionPresenter
    {
        public List<MediaSessionState> Shown { get; } = [];

        public int HideCount { get; private set; }

        public event Action? PlayRequested;

        public event Action? PauseRequested;

        public event Action? NextRequested;

        public event Action? PreviousRequested;

        public event Action<double>? SeekRequested;

        public void Show(MediaSessionState state) => Shown.Add(state);

        public void Hide() => HideCount++;

        public void RaisePlay() => PlayRequested?.Invoke();

        public void RaisePause() => PauseRequested?.Invoke();

        public void RaiseNext() => NextRequested?.Invoke();

        public void RaisePrevious() => PreviousRequested?.Invoke();

        public void RaiseSeek(double positionSeconds) => SeekRequested?.Invoke(positionSeconds);
    }
}
