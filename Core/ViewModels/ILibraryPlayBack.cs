using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;

namespace Musify.Native.Core.ViewModels
{
    // The playback commands the library pages start from their rows.
    public interface ILibraryPlayBack
    {
        bool CanControlPlayBack { get; }

        bool HasRemoteQueue { get; }

        bool UsesRemoteQueue { get; }

        Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken);

        Task StartRemotePlayBackAsync(PlayBackContext context, PlayBackStart start, CancellationToken cancellationToken);

        Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken);
    }
}
