using Native.Core.Api.Contracts;
using Native.Core.Models;

namespace Native.Core.Api;

/// <summary>Listening history and progress, likes, and mixes.</summary>
public sealed class ListeningApi
{
    private readonly MusifyApiHttp _http;

    internal ListeningApi(MusifyApiHttp http) => _http = http;

    public Task<IReadOnlyList<Track>> GetListeningHistoryAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IReadOnlyList<Track>>($"users/{Uri.EscapeDataString(userId)}/listening-history", authenticated: false, cancellationToken);

    public Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<ListeningStats>($"users/{Uri.EscapeDataString(userId)}/listening-stats", authenticated: false, cancellationToken);

    public Task<Track> GetLastListenedTrackAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Track>($"users/{Uri.EscapeDataString(userId)}/last-listened-track", authenticated: false, cancellationToken);

    public Task RecordListeningProgressAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken = default) =>
        _http.SendJsonNoContentAsync(HttpMethod.Put, $"tracks/listens/{listenId:D}/progress", new ListeningProgressRequest(playedSeconds), authenticated: true, cancellationToken);

    public Task<Page<Track>> GetLikedTracksAsync(int pageNumber = 1, int pageSize = MusifyApiHttp.DefaultPageSize, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<Track>>($"likes?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: true, cancellationToken);

    public Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken = default) =>
        _http.PostAsync<bool>("likes/toggle", new ToggleLikeRequest(trackId), authenticated: true, cancellationToken);

    public Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken = default) =>
        _http.GetAsync<IReadOnlyList<Mix>>("mixes", authenticated: true, cancellationToken);

    public Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Mix>($"mixes/{mixId:D}", authenticated: true, cancellationToken);
}
