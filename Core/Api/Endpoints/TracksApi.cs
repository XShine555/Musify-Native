using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class TracksApi(MusifyApiHttp http) : ITracksApi
    {
        public Uri GetTrackCoverUri(Guid trackId, CoverSize size) => http.GetCoverUri("tracks", trackId, size);

        public async Task<Page<Track>> SearchTracksAsync(
            string? name,
            string? genre,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken)
        {
            var query = MusifyApiHttp.BuildQuery(
                new QueryParameter("name", name),
                new QueryParameter("genre", genre),
                new QueryParameter("pageNumber", pageNumber),
                new QueryParameter("pageSize", pageSize));

            var result = await http.GetAsync<Page<TrackSearchItem>>(
                $"tracks?{query}",
                AuthRequirement.Optional,
                cancellationToken);

            return result.Map(item => item.Track);
        }

        public Task<Page<Track>> GetUserTracksAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            GetUserTracksAsync(userId, pageNumber, pageSize, UserTrackFilters.None, cancellationToken);

        public Task<Page<Track>> GetUserTracksAsync(
            string userId,
            int pageNumber,
            int pageSize,
            UserTrackFilters filters,
            CancellationToken cancellationToken)
        {
            var query = MusifyApiHttp.BuildQuery(
                new QueryParameter("pageNumber", pageNumber),
                new QueryParameter("pageSize", pageSize),
                new QueryParameter("search", filters.Search),
                new QueryParameter("genre", filters.Genre),
                new QueryParameter("audioStatus", filters.AudioStatus?.ToString()));

            return http.GetAsync<Page<Track>>(
                $"tracks/users/{Uri.EscapeDataString(userId)}?{query}",
                AuthRequirement.Optional,
                cancellationToken);
        }

        public async Task<TrackStream> GetTrackStreamAsync(Guid trackId, CancellationToken cancellationToken)
        {
            var stream = await http.GetAsync<TrackStream>(
                $"tracks/{trackId:D}/stream",
                AuthRequirement.Optional,
                cancellationToken);

            if (stream.ManifestUrl == null ||
                (stream.ManifestUrl.Scheme != Uri.UriSchemeHttp && stream.ManifestUrl.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(stream.ManifestUrl.UserInfo) ||
                !string.IsNullOrEmpty(stream.ManifestUrl.Fragment) ||
                string.IsNullOrWhiteSpace(stream.Ticket) ||
                stream.ExpiresInSeconds <= 0 ||
                (stream.PreviewDurationSeconds.HasValue && stream.PreviewDurationSeconds.Value <= 0))
            {
                throw new InvalidDataException("The Musify API returned invalid stream access details.");
            }

            return stream;
        }

        public Task<Track> ChangeTrackAsync(
            Guid trackId,
            ChangeTrackRequest request,
            CancellationToken cancellationToken) =>
            http.PutAsync<Track, ChangeTrackRequest>(
                $"tracks/{trackId:D}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Track> ChangeTrackImageAsync(
            Guid trackId,
            ChangeTrackImageRequest request,
            CancellationToken cancellationToken) =>
            http.PatchAsync<Track, ChangeTrackImageRequest>(
                $"tracks/{trackId:D}/image",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken) =>
            http.DeleteAsync($"tracks/{trackId:D}", AuthRequirement.Required, cancellationToken);

        public Task<IReadOnlyList<AvailableGenre>> GetAvailableGenresAsync(CancellationToken cancellationToken) =>
            http.GetAsync<IReadOnlyList<AvailableGenre>>(
                "genres/available",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<IReadOnlyList<PopulatedGenre>> GetPopulatedGenresAsync(CancellationToken cancellationToken) =>
            http.GetAsync<IReadOnlyList<PopulatedGenre>>("genres", AuthRequirement.Optional, cancellationToken);
    }
}
