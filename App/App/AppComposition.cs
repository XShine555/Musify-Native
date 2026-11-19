using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api;
using Musify.Native.Core.Auth;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Session;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;
using Musify.Native.PlayBack;
using Musify.Native.Services;
using Musify.Native.Shell.Services;

namespace Musify.Native.App
{
    public sealed class AppComposition : IAsyncDisposable
    {
        readonly HttpClient _httpClient;

        readonly MusifyViewModel _viewModel;

        readonly SessionState _session;

        readonly LibraryStore _libraryStore;

        readonly AuthenticationService? _ownedAuthentication;

        readonly ILoggerFactory? _ownedLoggerFactory;

        readonly object _lifecycleLock = new object();

        AvaloniaDialogService? _dialogService;

        IFilePickerService? _filePickerService;

        Task? _disposeTask;

        bool _disposed;

        AppComposition(HttpClient httpClient, AuthenticationService? ownedAuthentication,
            ILoggerFactory? ownedLoggerFactory, SessionState session,
            LibraryStore libraryStore, MusifyViewModel viewModel, INavigationService navigationService,
            IUiDispatcher uiDispatcher)
        {
            _ownedAuthentication = ownedAuthentication;
            _ownedLoggerFactory = ownedLoggerFactory;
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
            var loggerFactory = LoggerFactory.Create(builder => builder.AddDebug());
            var navigation = new NavigationService();
            var dispatcher = new AvaloniaUiDispatcher();
            IMediaPlayback? playback = null;
            AuthenticationService? authentication = null;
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
                    var offlineViewModel = CreateViewModel(
                        null,
                        session,
                        libraryStore,
                        playback,
                        null,
                        dispatcher,
                        navigation);

                    return new AppComposition(
                        httpClient,
                        ownedAuthentication: null,
                        loggerFactory,
                        session,
                        libraryStore,
                        offlineViewModel,
                        navigation,
                        dispatcher);
                }

                authentication = new AuthenticationService(httpClient, null, SecureSessionStoreFactory.Create(loggerFactory),
                    AuthenticationRedirectFlowFactory.Create(),
                    TimeProvider.System,
                    loggerFactory.CreateLogger<AuthenticationService>());

                session = new SessionState(authentication);
                var api = new MusifyApiClient(httpClient, options, authentication);
                var remoteQueue = new RemoteQueueClient(httpClient, options, authentication);
                libraryStore = new LibraryStore(api, session);
                var viewModel = CreateViewModel(api, session, libraryStore, playback, remoteQueue, dispatcher, navigation);

                return new AppComposition(
                    httpClient,
                    authentication,
                    loggerFactory,
                    session,
                    libraryStore,
                    viewModel,
                    navigation,
                    dispatcher);
            }
            catch
            {
                // Startup failed before any work began, so only synchronous resources are released here. The remote
                // queue client has started nothing and the failure ends startup, so its asynchronous disposal is skipped.
                playback?.Dispose();
                libraryStore?.Dispose();
                session?.Dispose();
                authentication?.Dispose();
                loggerFactory.Dispose();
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

            return new AppComposition(
                ownedHttpClient,
                ownedAuthentication: null,
                ownedLoggerFactory: null,
                session,
                store,
                viewModel,
                navigationService,
                uiDispatcher);
        }

        static MusifyViewModel CreateViewModel(MusifyApiClient? api, SessionState session, LibraryStore library,
            IMediaPlayback playback, RemoteQueueClient? remoteQueue, IUiDispatcher dispatcher,
            INavigationService navigation) =>
            new MusifyViewModel(api, playback, session, library, new TrackLibraryService(api, session, library),
                new PlaylistLibraryService(api, session, library), new AlbumLibraryService(api, session, library),
                remoteQueue, dispatcher, navigation,
                TimeProvider.System);

        public void AttachView(MainView view)
        {
            lock (_lifecycleLock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_dialogService != null)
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

        async Task DisposeCoreAsync()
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
                _ownedAuthentication?.Dispose();
                _ownedLoggerFactory?.Dispose();
                _httpClient.Dispose();
            }
        }
    }
}
