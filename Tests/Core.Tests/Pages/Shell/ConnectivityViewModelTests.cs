using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Tests.Support;

namespace Musify.Native.Core.Tests.Pages.Shell
{
    public sealed class ConnectivityViewModelTests
    {
        [Fact]
        public void TheOfflineStateFollowsTheConnectivityReports()
        {
            var connectivity = new ApiConnectivity();
            var viewModel = new ConnectivityViewModel(connectivity, new ImmediateDispatcher());
            var changes = new List<string?>();
            viewModel.PropertyChanged += (_, eventArgs) => changes.Add(eventArgs.PropertyName);

            connectivity.ReportUnreachable();

            Assert.True(viewModel.IsOffline);

            connectivity.ReportReachable();

            Assert.False(viewModel.IsOffline);
            Assert.Equal([nameof(ConnectivityViewModel.IsOffline), nameof(ConnectivityViewModel.IsOffline)], changes);
        }

        [Fact]
        public void RepeatedReportsOfTheSameStateRaiseNoChange()
        {
            var connectivity = new ApiConnectivity();
            var viewModel = new ConnectivityViewModel(connectivity, new ImmediateDispatcher());
            var changes = 0;
            viewModel.PropertyChanged += (_, _) => changes++;

            connectivity.ReportUnreachable();
            connectivity.ReportUnreachable();

            Assert.Equal(1, changes);
        }

        sealed class ImmediateDispatcher : Musify.Native.Core.Services.Ui.IUiDispatcher
        {
            public void Post(Action action) => action();
        }
    }
}
