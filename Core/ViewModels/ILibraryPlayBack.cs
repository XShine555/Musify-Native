using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;

namespace Musify.Native.Core.ViewModels
{
    public interface ILibraryPlayBack
    {
        Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken);

        Task StartRemotePlayBackAsync(PlayBackContext context, PlayBackStart start, CancellationToken cancellationToken);

        Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken);
    }
}
