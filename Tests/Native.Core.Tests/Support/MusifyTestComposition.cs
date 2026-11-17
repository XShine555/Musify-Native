using Native.Core.Api;
using Native.Core.PlayBack;
using Native.Core.Services;
using Native.Core.State;
using Native.Core.ViewModels;

namespace Native.Core.Tests.Support;

public sealed class MusifyTestComposition : IAsyncDisposable
{
    private readonly SessionState _session;
    private readonly LibraryStore _library;

    public MusifyTestComposition(MusifyApiClient? api, IMediaPlayback playback, IAuthenticationSession? authentication,
        RemoteQueueClient? remoteQueue = null, IUiDispatcher? dispatcher = null, INavigationService? navigation = null)
    {
        _session = new SessionState(authentication);
        _library = new LibraryStore(api, _session);
        ViewModel = new MusifyViewModel(api, playback, _session, _library,
            new TrackLibraryService(api, _session, _library),
            new PlaylistLibraryService(api, _session, _library),
            new AlbumLibraryService(api, _session, _library), remoteQueue, dispatcher, navigation);
    }

    public MusifyViewModel ViewModel { get; }

    public async ValueTask DisposeAsync()
    {
        await ViewModel.DisposeAsync();
        _library.Dispose();
        _session.Dispose();
    }
}
