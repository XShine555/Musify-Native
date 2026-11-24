using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Api;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Background;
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

        readonly BackgroundWork _background;

        public MusifyTestComposition(IMusifyApi api, IMediaPlayback playback, IAuthenticationSession authentication,
            IRemoteQueue remoteQueue, IUiDispatcher dispatcher, INavigationService navigation)
        {
            Time = TestClock.Create();
            _session = new SessionState(authentication);
            _library = new LibraryStore(api, _session, NullLogger<LibraryStore>.Instance);
            _background = new BackgroundWork(NullLogger<BackgroundWork>.Instance);
            ViewModel = new MusifyViewModel(api, playback, _session, _library,
                new TrackLibraryService(api, _session, _library),
                new PlaylistLibraryService(api, _session, _library),
                new AlbumLibraryService(api, _session, _library), remoteQueue, dispatcher, navigation,
                _background,
                Time, NullLogger<MusifyViewModel>.Instance, NullLogger<PlaybackCoordinator>.Instance);
        }

        public FakeTimeProvider Time { get; }

        public MusifyViewModel ViewModel { get; }

        public async ValueTask DisposeAsync()
        {
            await ViewModel.DisposeAsync();
            _library.Dispose();
            await _background.DisposeAsync();
            _session.Dispose();
        }
    }
}
