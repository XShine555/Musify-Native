using Avalonia.Controls;
using Native.Core.Playback;
using Native.Core.Services;
using Native.Core.ViewModels;
using Native.Playback;
using Native.Services;
using Native.Shell.Services;

namespace Native.App;

public sealed class AppComposition : IAsyncDisposable
{
    private readonly HttpClient _httpClient;
    private readonly MusifyViewModel _viewModel;
    private readonly object _lifecycleLock = new();
    private AvaloniaDialogService? _dialogService;
    private IFilePickerService? _filePickerService;
    private Task? _disposeTask;
    private bool _disposed;

    private AppComposition(HttpClient httpClient, MusifyViewModel viewModel, INavigationService navigationService,
        IUiDispatcher uiDispatcher)
    {
        _httpClient = httpClient;
        _viewModel = viewModel;
        NavigationService = navigationService;
        UiDispatcher = uiDispatcher;
    }

    public MusifyViewModel ViewModel => _viewModel;
    public INavigationService NavigationService { get; }
    public IUiDispatcher UiDispatcher { get; }
    public IDialogService DialogService => _dialogService ?? throw new InvalidOperationException("The view has not been attached.");
    public IFilePickerService FilePickerService => _filePickerService ?? throw new InvalidOperationException("The view has not been attached.");

    public static AppComposition CreateDefault()
    {
        var httpClient = new HttpClient();
        var navigation = new NavigationService();
        var dispatcher = new AvaloniaUiDispatcher();
        IMediaPlayback? playback = null;
        MusifyViewModel? viewModel = null;
        RemoteQueueClient? remoteQueue = null;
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
                viewModel = new MusifyViewModel(playback, dispatcher, navigation);
                return new AppComposition(httpClient, viewModel, navigation, dispatcher);
            }

            var authentication = new AuthenticationService(httpClient, null, SecureSessionStoreFactory.Create(),
                AuthenticationRedirectFlowFactory.Create());
            var api = new MusifyApiClient(httpClient, options, authentication);
            remoteQueue = new RemoteQueueClient(httpClient, options, authentication);
            viewModel = new MusifyViewModel(api, playback, authentication, remoteQueue, dispatcher, navigation);
            return new AppComposition(httpClient, viewModel, navigation, dispatcher);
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
            httpClient.Dispose();
            throw;
        }
    }

    public static AppComposition CreateForTesting(MusifyViewModel viewModel, HttpClient ownedHttpClient,
        INavigationService navigationService, IUiDispatcher uiDispatcher) =>
        new(ownedHttpClient, viewModel, navigationService, uiDispatcher);

    public void AttachView(MainView view)
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_dialogService is not null) throw new InvalidOperationException("This composition already owns a view.");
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
            _httpClient.Dispose();
        }
    }
}
