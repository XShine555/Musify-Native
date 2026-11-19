using Native.Core.Api;
using Native.Core.PlayBack;
using Native.Core.Services.Navigation;
using Native.Core.Services.Session;
using Native.Core.Services.Ui;
using Native.Core.State.Library;
using Native.Core.State.Session;
using Native.Core.ViewModels;

namespace Native.Core.Tests.Support
{
    public sealed class MusifyTestComposition : IAsyncDisposable
    {
        readonly SessionState _session;

        readonly LibraryStore _library;

        public MusifyTestComposition(MusifyApiClient? api, IMediaPlayback playback, IAuthenticationSession? authentication,
            RemoteQueueClient? remoteQueue, IUiDispatcher? dispatcher, INavigationService? navigation)
        {
            _session = new SessionState(authentication);
            _library = new LibraryStore(api, _session);
            ViewModel = new MusifyViewModel(api, playback, _session, _library,
                new TrackLibraryService(api, _session, _library),
                new PlaylistLibraryService(api, _session, _library),
                new AlbumLibraryService(api, _session, _library), remoteQueue, dispatcher, navigation,
                TestClock.Create());
        }

        public MusifyViewModel ViewModel { get; }

        public async ValueTask DisposeAsync()
        {
            await ViewModel.DisposeAsync();
            _library.Dispose();
            _session.Dispose();
        }
    }
}
