using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class TracksApi : ITracksApi
    {
        readonly MusifyApiHttp _http;

        internal TracksApi(MusifyApiHttp http) => _http = http;

        public Uri GetTrackCoverUri(Guid trackId, CoverSize size) => _http.GetCoverUri("tracks", trackId, size);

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

            var path = $"tracks?{query}";

            var result = await _http.GetAsync<TrackSearchPage>(path, AuthRequirement.Optional, cancellationToken);

            return new Page<Track>(
                result.Items.Select(item => item.Track).ToArray(),
                result.PageNumber,
                result.PageSize,
                result.PageCount,
                result.TotalItemCount,
                result.HasPreviousPage,
                result.HasNextPage);
        }

        public Task<Track> GetTrackAsync(Guid trackId, CancellationToken cancellationToken) =>
            _http.GetAsync<Track>($"tracks/{trackId:D}", AuthRequirement.Optional, cancellationToken);

        public Task<Page<Track>> GetUserTracksAsync(
            string userId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken) =>
            GetUserTracksAsync(userId, pageNumber, pageSize, new UserTrackFilters(null, null, null), cancellationToken);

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

            return _http.GetAsync<Page<Track>>(
                $"tracks/users/{Uri.EscapeDataString(userId)}?{query}",
                AuthRequirement.Optional,
                cancellationToken);
        }

        public async Task<TrackStream> GetTrackStreamAsync(Guid trackId, CancellationToken cancellationToken)
        {
            var stream = await _http.GetAsync<TrackStream>(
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
            _http.PutAsync<Track, ChangeTrackRequest>(
                $"tracks/{trackId:D}",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<Track> ChangeTrackImageAsync(
            Guid trackId,
            ChangeTrackImageRequest request,
            CancellationToken cancellationToken) =>
            _http.PatchAsync<Track, ChangeTrackImageRequest>(
                $"tracks/{trackId:D}/image",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken) =>
            _http.DeleteAsync($"tracks/{trackId:D}", AuthRequirement.Required, cancellationToken);

        public Task<IReadOnlyList<AvailableGenre>> GetAvailableGenresAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<AvailableGenre>>(
                "genres/available",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<IReadOnlyList<PopulatedGenre>> GetPopulatedGenresAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<PopulatedGenre>>("genres", AuthRequirement.Optional, cancellationToken);
    }
}
