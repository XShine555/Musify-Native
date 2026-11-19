using System.Globalization;
using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Users;

namespace Musify.Native.Core.Api
{
    /// <summary>Listening history and progress, likes, and mixes.</summary>
    public sealed class ListeningApi
    {
        readonly MusifyApiHttp _http;

        internal ListeningApi(MusifyApiHttp http) => _http = http;

        public Task<IReadOnlyList<Track>> GetListeningHistoryAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<Track>>(
                $"users/{Uri.EscapeDataString(userId)}/listening-history",
                authenticated: false,
                cancellationToken);

        public Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<ListeningStats>(
                $"users/{Uri.EscapeDataString(userId)}/listening-stats",
                authenticated: false,
                cancellationToken);

        public Task<Track> GetLastListenedTrackAsync(string userId, CancellationToken cancellationToken) =>
            _http.GetAsync<Track>(
                $"users/{Uri.EscapeDataString(userId)}/last-listened-track",
                authenticated: false,
                cancellationToken);

        public Task RecordListeningProgressAsync(
            Guid listenId,
            double playedSeconds,
            CancellationToken cancellationToken) =>
            _http.SendJsonNoContentAsync(
                HttpMethod.Put,
                $"tracks/listens/{listenId:D}/progress",
                new ListeningProgressRequest(playedSeconds),
                authenticated: true,
                cancellationToken);

        public Task<Page<Track>> GetLikedTracksAsync(int pageNumber, int pageSize, CancellationToken cancellationToken) =>
            _http.GetAsync<Page<Track>>(
                $"likes?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString(CultureInfo.InvariantCulture)), ("pageSize", pageSize.ToString(CultureInfo.InvariantCulture)))}",
                authenticated: true,
                cancellationToken);

        public Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken) =>
            _http.PostAsync<bool>(
                "likes/toggle",
                new ToggleLikeRequest(trackId),
                authenticated: true,
                cancellationToken);

        public Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken) =>
            _http.GetAsync<IReadOnlyList<Mix>>("mixes", authenticated: true, cancellationToken);

        public Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken) =>
            _http.GetAsync<Mix>($"mixes/{mixId:D}", authenticated: true, cancellationToken);
    }
}
