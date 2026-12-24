using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public interface IPlayBackMode
    {
        bool IsPlayBackOwnedByThisDevice { get; }

        Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task TogglePlayBackAsync(TrackViewModel currentTrack, CancellationToken cancellationToken);

        Task PlayPreviousAsync(CancellationToken cancellationToken);

        Task PlayNextAsync(CancellationToken cancellationToken);

        void Seek(double positionSeconds);

        void OnEngineStateChanged(MediaPlayBackState state);

        Task OnEngineEndedAsync(CancellationToken cancellationToken);
    }
}
