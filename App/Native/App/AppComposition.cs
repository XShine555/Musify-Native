using Avalonia.Controls;
using Native.Core.Api;
using Native.Core.Auth;
using Native.Core.PlayBack;
using Native.Core.Services.Navigation;
using Native.Core.Services.Session;
using Native.Core.Services.Ui;
using Native.Core.State.Library;
using Native.Core.State.Session;
using Native.Core.ViewModels;
using Native.PlayBack;
using Native.Services;
using Native.Shell.Services;

namespace Native.App
{
    public sealed class AppComposition : IAsyncDisposable
    {
        private readonly HttpClient _httpClient;

        private readonly MusifyViewModel _viewModel;

        private readonly SessionState _session;

        private readonly LibraryStore _libraryStore;

        private readonly object _lifecycleLock = new();

        private AvaloniaDialogService? _dialogService;

        private IFilePickerService? _filePickerService;

        private Task? _disposeTask;

        private bool _disposed;

        private AppComposition(HttpClient httpClient, SessionState session, LibraryStore libraryStore,
            MusifyViewModel viewModel, INavigationService navigationService,
            IUiDispatcher uiDispatcher)
        {
            _httpClient = httpClient;
            _session = session;
            _libraryStore = libraryStore;
            _viewModel = viewModel;
            NavigationService = navigationService;
            UiDispatcher = uiDispatcher;
        }

        public MusifyViewModel ViewModel => _viewModel;

        public INavigationService NavigationService { get; }

        public IUiDispatcher UiDispatcher { get; }

        public IDialogService DialogService =>
            _dialogService ?? throw new InvalidOperationException("The view has not been attached.");

        public IFilePickerService FilePickerService =>
            _filePickerService ?? throw new InvalidOperationException("The view has not been attached.");

        public static AppComposition CreateDefault()
        {
            var httpClient = new HttpClient();
            var navigation = new NavigationService();
            var dispatcher = new AvaloniaUiDispatcher();
            IMediaPlayback? playback = null;
            MusifyViewModel? viewModel = null;
            RemoteQueueClient? remoteQueue = null;
            SessionState? session = null;
            LibraryStore? libraryStore = null;
            try
            {
                playback = PlaybackFactory.Create();

                MusifyApiOptions options;
                try
                {
                    options = MusifyApiOptions.FromEnvironment();
                }
                catch (InvalidOperationException)
                {
                    session = new SessionState(null);
                    libraryStore = new LibraryStore(null, session);
                    viewModel = CreateViewModel(null, session, libraryStore, playback, null, dispatcher, navigation);

                    return new AppComposition(httpClient, session, libraryStore, viewModel, navigation, dispatcher);
                }

                var authentication = new AuthenticationService(httpClient, null, SecureSessionStoreFactory.Create(),
                    AuthenticationRedirectFlowFactory.Create());

                session = new SessionState(authentication);
                var api = new MusifyApiClient(httpClient, options, authentication);
                remoteQueue = new RemoteQueueClient(httpClient, options, authentication);
                libraryStore = new LibraryStore(api, session);
                viewModel = CreateViewModel(api, session, libraryStore, playback, remoteQueue, dispatcher, navigation);

                return new AppComposition(httpClient, session, libraryStore, viewModel, navigation, dispatcher);
            }
            catch
            {
                if (viewModel is not null)
                    viewModel.DisposeAsync().AsTask().GetAwaiter().GetResult();
                else
                {
                    if (remoteQueue is not null)
                        remoteQueue.DisposeAsync().AsTask().GetAwaiter().GetResult();
                    playback?.Dispose();
                }

                libraryStore?.Dispose();
                session?.Dispose();
                httpClient.Dispose();

                throw;
            }
        }

        public static AppComposition CreateForTesting(MusifyApiClient? api, IMediaPlayback playback,
            IAuthenticationSession? authentication, RemoteQueueClient? remoteQueue, HttpClient ownedHttpClient,
            INavigationService navigationService, IUiDispatcher uiDispatcher)
        {
            var session = new SessionState(authentication);
            var store = new LibraryStore(api, session);
            var viewModel = CreateViewModel(api, session, store, playback, remoteQueue, uiDispatcher, navigationService);

            return new AppComposition(ownedHttpClient, session, store, viewModel, navigationService, uiDispatcher);
        }

        private static MusifyViewModel CreateViewModel(MusifyApiClient? api, SessionState session, LibraryStore library,
            IMediaPlayback playback, RemoteQueueClient? remoteQueue, IUiDispatcher dispatcher,
            INavigationService navigation) =>
            new(api, playback, session, library, new TrackLibraryService(api, session, library),
                new PlaylistLibraryService(api, session, library), new AlbumLibraryService(api, session, library),
                remoteQueue, dispatcher, navigation);

        public void AttachView(MainView view)
        {
            lock (_lifecycleLock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_dialogService is not null)
                    throw new InvalidOperationException("This composition already owns a view.");

                _dialogService = new AvaloniaDialogService(view.DialogHost, UiDispatcher, view.SetDialogBackgroundState);
                _filePickerService = new AvaloniaFilePickerService(() => TopLevel.GetTopLevel(view));
            }
        }

        public ValueTask DisposeAsync()
        {
            lock (_lifecycleLock)
            {
                _disposed = true;
                _disposeTask ??= DisposeCoreAsync();

                return new ValueTask(_disposeTask);
            }
        }

        private async Task DisposeCoreAsync()
        {
            _dialogService?.Dispose();
            try
            {
                await _viewModel.DisposeAsync();
            }
            finally
            {
                _libraryStore.Dispose();
                _session.Dispose();
                _httpClient.Dispose();
            }
        }
    }
}
