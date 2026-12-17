using Microsoft.Extensions.Logging.Abstractions;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Scenarios;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Profile
{
    public sealed class ProfileViewModelFixture : ScenarioFixture
    {
        protected override async Task RunAsync()
        {
            var handler = new ProfileHandler();
            using var http = new HttpClient(handler);
            var authentication = new TestAuthentication(new AuthenticatedUser("viewer", "Viewer"));
            var dispatcher = new QueuedDispatcher();
            var api = new MusifyApiClient(
                http,
                TestApi.StorageClient,
                new MusifyApiOptions { BaseAddress = new Uri("https://musify.test/api/") },
                authentication,
                NullLoggerFactory.Instance);
            await using var host = new MusifyTestComposition(api, new TestPlayBack(), authentication,
                dispatcher: dispatcher, navigation: new NavigationService(), remoteQueue: new LocalOnlyQueue());
            var viewModel = host.ViewModel;
            Check(!viewModel.Profile.OpenUserProfileCommand.CanExecute(null),
                "Open profile command requires a user summary");

            var profileA = viewModel.Profile.LoadUserProfileAsync(
                "profile-a",
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.ProfileARequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var profileB = viewModel.Profile.LoadUserProfileAsync(
                "profile-b",
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.ProfileBRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            handler.ProfileBGate.TrySetResult();
            await profileB;
            Check(viewModel.Profile.ProfileUser?.Id == "profile-b", "Newest profile request applies its result");
            handler.ProfileAGate.TrySetResult();
            await profileA;
            Check(viewModel.Profile.ProfileUser?.Id == "profile-b",
                "Successful superseded profile response cannot replace the newest result");

            var failingProfile = viewModel.Profile.LoadUserProfileAsync(
                "profile-error",
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.ProfileErrorRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await viewModel.Profile.OpenUserProfileCommand.ExecuteAsync(
                new UserSummary("target", "Target", null, null, null, IsFollowedByViewer: false));
            handler.FailProfileError = true;
            handler.ProfileErrorGate.TrySetResult();
            await failingProfile;
            Check(viewModel.Profile.ProfileUser?.Id == "target",
                "A failed superseded profile request leaves the newer profile visible");
            Check(viewModel.Shell.HasError, "Superseded profile failure retains the existing global error behavior");

            await viewModel.Profile.OpenUserProfileCommand.ExecuteAsync(
                new UserSummary("target", "Target", null, null, null, IsFollowedByViewer: false));
            viewModel.Search.Users.Add(new UserSummary("target", "Target", null, null, null, IsFollowedByViewer: false));
            await viewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);
            Check(viewModel.Profile.IsFollowingProfile && viewModel.Profile.ProfileUser?.FollowersCount == 5 &&
                  viewModel.Search.Users.Single().IsFollowedByViewer,
                "Follow updates profile state, follower count, and search result state");
            await viewModel.Profile.ToggleFollowCommand.ExecuteAsync(null);
            Check(!viewModel.Profile.IsFollowingProfile && viewModel.Profile.ProfileUser?.FollowersCount == 4 &&
                  !viewModel.Search.Users.Single().IsFollowedByViewer,
                "Unfollow restores profile and search result state");

            var staleProfile = viewModel.Profile.LoadUserProfileAsync(
                "account-stale",
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.AccountStaleRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(new AuthenticatedUser("viewer-2", "Viewer Two"));
            Check(dispatcher.PendingCount == 2, "Account change queues library and shell updates for UI dispatch");
            handler.AccountStaleGate.TrySetResult();
            await staleProfile;
            Check(viewModel.Profile.ProfileUser?.Id == "target",
                "Successful account-stale profile response is rejected before UI dispatch");

            var staleFailure = viewModel.Profile.LoadUserProfileAsync(
                "account-stale-error",
                cancellationToken: TestContext.Current.CancellationToken);
            await handler.AccountStaleErrorRequested.Task.WaitAsync(TimeSpan.FromSeconds(3));
            authentication.SetUser(new AuthenticatedUser("viewer-3", "Viewer Three"));
            handler.FailAccountStaleError = true;
            Check(dispatcher.PendingCount == 4, "Second account change queues library and shell updates for UI dispatch");
            handler.AccountStaleErrorGate.TrySetResult();
            await staleFailure;
            Check(viewModel.Profile.ProfileUser?.Id == "target",
                "Stale account failure leaves the prior profile state untouched");
            Check(!viewModel.Shell.HasError, "Account change suppresses stale profile errors before UI dispatch");

        }
    }
}
