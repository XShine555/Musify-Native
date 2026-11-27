using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api
{
    public interface IListeningApi
    {
        Task<PlaybackPublicConfig> GetPlaybackConfigAsync(CancellationToken cancellationToken);

        Task<IReadOnlyList<Track>> GetListeningHistoryAsync(
            string userId,
            CancellationToken cancellationToken
        );

        Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken);

        Task<Track> GetLastListenedTrackAsync(string userId, CancellationToken cancellationToken);

        Task RecordListeningProgressAsync(
            Guid listenId,
            double playedSeconds,
            CancellationToken cancellationToken
        );

        Task<Page<Track>> GetLikedTracksAsync(
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken);

        Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken);

        Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken);
    }
}
