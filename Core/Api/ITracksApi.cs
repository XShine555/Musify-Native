using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public interface ITracksApi
    {
        Uri GetTrackCoverUri(Guid trackId, CoverSize size);

        Task<Page<Track>> SearchTracksAsync(
            string? name,
            string? genre,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Track> GetTrackAsync(Guid trackId, CancellationToken cancellationToken);

        Task<Page<Track>> GetUserTracksAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<TrackStream> GetTrackStreamAsync(Guid trackId, CancellationToken cancellationToken);

        Task<Page<Track>> GetUserTracksAsync(
            string userId,
            int pageNumber,
            int pageSize,
            UserTrackFilters filters,
            CancellationToken cancellationToken);

        Task<Track> ChangeTrackAsync(
            Guid trackId,
            ChangeTrackRequest request,
            CancellationToken cancellationToken
        );

        Task<Track> ChangeTrackImageAsync(
            Guid trackId,
            ChangeTrackImageRequest request,
            CancellationToken cancellationToken
        );

        Task DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken);

        Task<IReadOnlyList<AvailableGenre>> GetAvailableGenresAsync(CancellationToken cancellationToken);

        Task<IReadOnlyList<PopulatedGenre>> GetPopulatedGenresAsync(CancellationToken cancellationToken);
    }
}
