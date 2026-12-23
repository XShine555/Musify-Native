using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Services.Caching;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class ConnectivityViewModel : ObservableObject
    {
        readonly IUiDispatcher _dispatcher;

        bool _isOffline;

        public ConnectivityViewModel(ApiConnectivity connectivity, IUiDispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _isOffline = connectivity.IsOffline;
            connectivity.OfflineChanged += OnOfflineChanged;
        }

        public bool IsOffline
        {
            get => _isOffline;
            private set => SetProperty(ref _isOffline, value);
        }

        void OnOfflineChanged(bool isOffline) => _dispatcher.Post(() => IsOffline = isOffline);
    }
}
