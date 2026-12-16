namespace Musify.Native.Core.ViewModels
{
    public interface ITrackLikes
    {
        Task ToggleAsync(TrackViewModel track, CancellationToken cancellationToken);
    }
}
