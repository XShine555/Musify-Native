using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class ListeningApi : IListeningApi
    {
        readonly MusifyApiHttp _http;

        internal ListeningApi(MusifyApiHttp http) => _http = http;

        public Task<PlayBackPublicConfig> GetPlayBackConfigAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<PlayBackPublicConfig>("config/playback", AuthRequirement.Optional, cancellationToken);

        public Task<IReadOnlyList<Track>> GetListeningHistoryAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<Track>>(
                $"users/{Uri.EscapeDataString(userId)}/listening-history",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<ListeningStats>(
                $"users/{Uri.EscapeDataString(userId)}/listening-stats",
                AuthRequirement.Optional,
                cancellationToken);

        public Task<Track> GetLastListenedTrackAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<Track>(
                $"users/{Uri.EscapeDataString(userId)}/last-listened-track",
                AuthRequirement.Optional,
                cancellationToken);

        public Task RecordListeningProgressAsync(
            Guid listenId,
            double playedSeconds,
            CancellationToken cancellationToken) =>
            _http.SendJsonNoContentAsync(
                HttpMethod.Put,
                $"tracks/listens/{listenId:D}/progress",
                new ListeningProgressRequest(playedSeconds),
                AuthRequirement.Required,
                cancellationToken);

        public Task<Page<Track>> GetLikedTracksAsync(int pageNumber, int pageSize, CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Track>>(
                $"likes?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Required,
                cancellationToken);

        public Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken) =>
            _http.PostAsync<bool, ToggleLikeRequest>(
                "likes/toggle",
                new ToggleLikeRequest(trackId),
                AuthRequirement.Required,
                cancellationToken);

        public Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<Mix>>("mixes", AuthRequirement.Required, cancellationToken);

        public Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken) =>
            _http.GetAsync<Mix>($"mixes/{mixId:D}", AuthRequirement.Required, cancellationToken);
    }
}
