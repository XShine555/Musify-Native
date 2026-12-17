using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class AccountNavigationTests
    {
        [Fact]
        public async Task TheAccountRouteOpensTheProfileOfTheSignedInUser()
        {
            await using var host = new ViewModelHost(
                new LibraryServer(),
                signedIn: true,
                remoteQueue: new LocalOnlyQueue(),
                playBack: null,
                dispatcher: null);
            await host.InitializeAsync();
            var profileOpened = new TaskCompletionSource<NativeRoute>(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Navigation.NavigationRequested += route => profileOpened.TrySetResult(route);

            host.Navigation.Navigate(NativeRoute.Account, recordHistory: true);

            var route = await profileOpened.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(NativeRoute.UserProfile, route);
            Assert.Equal(LibraryServer.OwnerId, host.ViewModel.Profile.RequestedUserId);
        }
    }
}
