using Musify.Native.Core.Api;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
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
