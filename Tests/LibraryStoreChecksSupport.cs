using System.Net;
using System.Text;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Api;

namespace Native.Tests;

internal static class LibraryStoreChecksSupport
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static TestAuthentication CreateAuthentication(string accountId = "owner") =>
        new(new AuthenticatedUser(accountId, accountId));

    // MusifyApiClient sets BaseAddress on the HttpClient it receives, so one client is shared per HttpClient.
    private static readonly ConditionalWeakTable<HttpClient, MusifyApiClient> ApiClients = new();

    public static MusifyApiClient CreateApi(HttpClient http, TestAuthentication authentication) =>
        ApiClients.GetValue(http, client => new MusifyApiClient(client,
            new MusifyApiOptions(new Uri("https://musify.test/api/")), authentication));

    public static HttpResponseMessage Json<T>(T value, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode) { Content = new StringContent(JsonSerializer.Serialize(value, JsonOptions), Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Page<T>(IReadOnlyList<T> items, int? totalCount = null,
        int pageNumber = 1, bool hasNextPage = false) =>
        Json(new Page<T>(items, pageNumber, 50, 1, totalCount ?? items.Count, pageNumber > 1, hasNextPage));

    public static Track Track(int id, string owner = "owner", string? title = null) => new(
        Guid.Parse($"10000000-0000-0000-0000-{id:000000000000}"), title ?? $"Track {id}", "Artist",
        "Completed", 120, 0, DateTime.UnixEpoch, DateTime.UnixEpoch, owner, [], false);

    public static Playlist Playlist(int id, string name = "Playlist") => new(
        Guid.Parse($"20000000-0000-0000-0000-{id:000000000000}"), name, null, null, null, null,
        "Private", DateTime.UnixEpoch, DateTime.UnixEpoch, []);

    public static Album Album(int id, string owner = "owner") => new(
        Guid.Parse($"30000000-0000-0000-0000-{id:000000000000}"), $"Album {id}", null, null,
        owner, 0, null, null, null, DateTime.UnixEpoch, DateTime.UnixEpoch, []);

    public static HttpResponseMessage Empty(HttpStatusCode statusCode = HttpStatusCode.NoContent) => new(statusCode);

    internal sealed class TestAuthentication(AuthenticatedUser? user) : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = user;
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;

        public void SetUser(AuthenticatedUser? value)
        {
            CurrentUser = value;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }

        public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SignOutAsync(CancellationToken cancellationToken = default) { SetUser(null); return Task.CompletedTask; }
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>("test-token");
    }

    internal sealed class TestHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
