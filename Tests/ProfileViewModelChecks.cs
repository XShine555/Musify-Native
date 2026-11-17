using System.Net;
using System.Text;
using Native.Core.Models;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.Api;
using Native.Core.ViewModels;

namespace Native.Tests;

internal static class ProfileViewModelChecks
{
    private const string EmptyPage = """
        {"items":[],"pageNumber":1,"pageSize":50,"pageCount":0,"totalItemCount":0,"hasPreviousPage":false,"hasNextPage":false}
        """;

    public static async Task RunAsync()
    {
        var handler = new ProfileHandler();
        using var http = new HttpClient(handler);
        var authentication = new TestAuthentication();
        var dispatcher = new QueuedDispatcher();
        var api = new MusifyApiClient(http, new(new Uri("https://musify.test/api/")), authentication);
        await using var host = new MusifyTestComposition(api, new TestPlayback(), authentication,
            dispatcher: dispatcher, navigation: new NavigationService());
        var viewModel = host.ViewModel;
        Check(!viewModel.Profile.OpenUserProfileCommand.CanExecute(null), "Open profile command requires a user summary");

        var profileA = viewModel.Profile.LoadUserProfileAsync("profile-a");
        await handler.ProfileARequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        var profileB = viewModel.Profile.LoadUserProfileAsync("profile-b");
        await handler.ProfileBRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        handler.ProfileBGate.TrySetResult();
        await profileB;
        Check(viewModel.Profile.ProfileUser?.Id == "profile-b", "Newest profile request applies its result");
        handler.ProfileAGate.TrySetResult();
        await profileA;
        Check(viewModel.Profile.ProfileUser?.Id == "profile-b", "Successful superseded profile response cannot replace the newest result");

        var failingProfile = viewModel.Profile.LoadUserProfileAsync("profile-error");
        await handler.ProfileErrorRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await viewModel.Profile.OpenUserProfileCommand.ExecuteAsync(new UserSummary("target", "Target", null, null, null, false));
        handler.FailProfileError = true;
        handler.ProfileErrorGate.TrySetResult();
        await failingProfile;
        Check(viewModel.Profile.ProfileUser?.Id == "target", "A failed superseded profile request leaves the newer profile visible");
        Check(viewModel.HasError, "Superseded profile failure retains the existing global error behavior");

        await viewModel.Profile.OpenUserProfileCommand.ExecuteAsync(new UserSummary("target", "Target", null, null, null, false));
        viewModel.Search.Users.Add(new UserSummary("target", "Target", null, null, null, false));
        await viewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);
        Check(viewModel.Profile.IsFollowingProfile && viewModel.Profile.ProfileUser?.FollowersCount == 5 &&
              viewModel.Search.Users.Single().IsFollowedByViewer,
            "Follow updates profile state, follower count, and search result state");
        await viewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);
        Check(!viewModel.Profile.IsFollowingProfile && viewModel.Profile.ProfileUser?.FollowersCount == 4 &&
              !viewModel.Search.Users.Single().IsFollowedByViewer,
            "Unfollow restores profile and search result state");

        var staleProfile = viewModel.Profile.LoadUserProfileAsync("account-stale");
        await handler.AccountStaleRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        authentication.SetUser(new AuthenticatedUser("viewer-2", "Viewer Two"));
        Check(dispatcher.PendingCount == 2, "Account change queues library and shell updates for UI dispatch");
        handler.AccountStaleGate.TrySetResult();
        await staleProfile;
        Check(viewModel.Profile.ProfileUser?.Id == "target", "Successful account-stale profile response is rejected before UI dispatch");

        var staleFailure = viewModel.Profile.LoadUserProfileAsync("account-stale-error");
        await handler.AccountStaleErrorRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
        authentication.SetUser(new AuthenticatedUser("viewer-3", "Viewer Three"));
        handler.FailAccountStaleError = true;
        Check(dispatcher.PendingCount == 4, "Second account change queues library and shell updates for UI dispatch");
        handler.AccountStaleErrorGate.TrySetResult();
        await staleFailure;
        Check(viewModel.Profile.ProfileUser?.Id == "target", "Stale account failure leaves the prior profile state untouched");
        Check(!viewModel.HasError, "Account change suppresses stale profile errors before UI dispatch");

        await viewModel.DisposeAsync();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Failed: " + message);
        Console.WriteLine("PASS: " + message);
    }

    private sealed class ProfileHandler : HttpMessageHandler
    {
        public TaskCompletionSource ProfileARequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProfileAGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProfileBRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProfileBGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProfileErrorRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ProfileErrorGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AccountStaleRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AccountStaleGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AccountStaleErrorRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AccountStaleErrorGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool FailProfileError { get; set; }
        public bool FailAccountStaleError { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/profile", StringComparison.Ordinal))
            {
                var userId = path.Split('/')[3];
                var gate = userId switch
                {
                    "profile-a" => (ProfileARequested, ProfileAGate),
                    "profile-b" => (ProfileBRequested, ProfileBGate),
                    "profile-error" => (ProfileErrorRequested, ProfileErrorGate),
                    "account-stale" => (AccountStaleRequested, AccountStaleGate),
                    "account-stale-error" => (AccountStaleErrorRequested, AccountStaleErrorGate),
                    _ => default
                };
                gate.Item1?.TrySetResult();
                if (gate.Item2 is not null) await gate.Item2.Task.WaitAsync(cancellationToken);
                if ((userId == "profile-error" && FailProfileError) ||
                    (userId == "account-stale-error" && FailAccountStaleError))
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                return Json($"{{\"id\":\"{userId}\",\"name\":\"{userId}\",\"createdAt\":\"1970-01-01T00:00:00Z\",\"followersCount\":4,\"followingCount\":2,\"isFollowing\":false,\"canViewFollowers\":true}}");
            }

            if (path.StartsWith("/api/tracks/users/", StringComparison.Ordinal) ||
                path.StartsWith("/api/albums/users/", StringComparison.Ordinal) ||
                path.StartsWith("/api/playlists/users/", StringComparison.Ordinal))
                return Json(EmptyPage);

            if (path.StartsWith("/api/users/target/follow", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.NoContent);

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string value) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(value, Encoding.UTF8, "application/json")
        };
    }

    private sealed class TestAuthentication : IAuthenticationSession
    {
        public AuthenticatedUser? CurrentUser { get; private set; } = new("viewer", "Viewer");
        public bool IsConfigured => true;
        public event EventHandler? CurrentUserChanged;
        public void SetUser(AuthenticatedUser? user)
        {
            CurrentUser = user;
            CurrentUserChanged?.Invoke(this, EventArgs.Empty);
        }
        public Task SignInAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SignOutAsync(CancellationToken cancellationToken = default) { SetUser(null); return Task.CompletedTask; }
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(CurrentUser is null ? null : "test-token");
    }

    private sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _pending = new();
        public int PendingCount => _pending.Count;
        public void Post(Action action) => _pending.Enqueue(action);
    }

    private sealed class TestPlayback : IMediaPlayback
    {
        public event Action<MediaPlaybackState>? StateChanged { add { } remove { } }
        public event Action? Ended { add { } remove { } }
        public Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Pause() { }
        public void Resume() { }
        public void Stop() { }
        public void Seek(double positionSeconds) { }
        public void SetVolume(double volume) { }
        public void Dispose() { }
    }
}
