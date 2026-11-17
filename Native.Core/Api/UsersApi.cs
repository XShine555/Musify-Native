using Native.Core.Models;

namespace Native.Core.Api;

/// <summary>User search, profiles, and follow relationships.</summary>
public sealed class UsersApi
{
    private readonly MusifyApiHttp _http;

    internal UsersApi(MusifyApiHttp http) => _http = http;

    public Task<Page<UserSummary>> SearchUsersAsync(string? usernameSearch, int pageNumber = 1, int pageSize = 24, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<UserSummary>>($"users?{MusifyApiHttp.BuildQuery(("usernameSearch", usernameSearch), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<User> GetUserAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<User>($"users/{Uri.EscapeDataString(userId)}", authenticated: false, cancellationToken);

    public Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<UserProfile>($"users/{Uri.EscapeDataString(userId)}/profile", authenticated: false, cancellationToken);

    public Task<Page<UserSummary>> GetFollowersAsync(string userId, int pageNumber = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<UserSummary>>($"users/{Uri.EscapeDataString(userId)}/followers?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<Page<UserSummary>> GetFollowingAsync(string userId, int pageNumber = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Page<UserSummary>>($"users/{Uri.EscapeDataString(userId)}/following?{MusifyApiHttp.BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

    public Task<bool> IsFollowingAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.GetAsync<bool>($"users/{Uri.EscapeDataString(userId)}/is-following", authenticated: true, cancellationToken);

    public Task FollowUserAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.SendNoContentAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(userId)}/follow", authenticated: true, cancellationToken);

    public Task UnfollowUserAsync(string userId, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync($"users/{Uri.EscapeDataString(userId)}/follow", authenticated: true, cancellationToken);
}
