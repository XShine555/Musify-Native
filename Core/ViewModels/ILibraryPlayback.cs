using Musify.Native.Core.Models.Playback.Contexts;
using Musify.Native.Core.Models.Playback.Starts;

namespace Musify.Native.Core.ViewModels
{
    // The playback commands the library pages start from their rows.
    public interface ILibraryPlayback
    {
        bool CanControlPlayback { get; }

        bool HasRemoteQueue { get; }

        bool UsesRemoteQueue { get; }

        Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken);

        Task StartRemotePlaybackAsync(PlaybackContext context, PlaybackStart start, CancellationToken cancellationToken);

        Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken);
    }
}
