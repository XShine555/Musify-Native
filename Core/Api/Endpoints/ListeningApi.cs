using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class ListeningApi(MusifyApiHttp http) : IListeningApi
    {
        public Task<PlayBackPublicConfig> GetPlayBackConfigAsync(CancellationToken cancellationToken) =>
            http.GetAsync<PlayBackPublicConfig>("config/playback", AuthRequirement.Optional, cancellationToken);

        public Task<IReadOnlyList<Track>> GetListeningHistoryAsync(string userId, CancellationToken cancellationToken) =>
            http.GetAsync<IReadOnlyList<Track>>(
                $"users/{Uri.EscapeDataString(userId)}/listening-history",
                AuthRequirement.Required,
                cancellationToken);

        public Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken) =>
            http.GetAsync<ListeningStats>(
                $"users/{Uri.EscapeDataString(userId)}/listening-stats",
                AuthRequirement.Required,
                cancellationToken);

        public Task RecordListeningProgressAsync(
            Guid listenId,
            double playedSeconds,
            CancellationToken cancellationToken) =>
            http.SendJsonNoContentAsync(
                HttpMethod.Put,
                $"tracks/listens/{listenId:D}/progress",
                new ListeningProgressRequest(playedSeconds),
                AuthRequirement.Required,
                cancellationToken);

        public Task<Page<Track>> GetLikedTracksAsync(int pageNumber, int pageSize, CancellationToken cancellationToken) =>
            http.GetAsync<Page<Track>>(
                $"likes?{MusifyApiHttp.BuildQuery(
                    new QueryParameter("pageNumber", pageNumber),
                    new QueryParameter("pageSize", pageSize))}",
                AuthRequirement.Required,
                cancellationToken);

        public Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken) =>
            http.PostAsync<bool, ToggleLikeRequest>(
                "likes/toggle",
                new ToggleLikeRequest(trackId),
                AuthRequirement.Required,
                cancellationToken);

        public Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken) =>
            http.GetAsync<IReadOnlyList<Mix>>("mixes", AuthRequirement.Required, cancellationToken);

        public Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken) =>
            http.GetAsync<Mix>($"mixes/{mixId:D}", AuthRequirement.Required, cancellationToken);
    }
}
