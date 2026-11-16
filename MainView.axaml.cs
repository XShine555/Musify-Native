using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Native.Pages;
using Native.Core.Playback;
using Native.Playback;
using Native.Shared.Components;
using Native.Core.Services;
using Native.Services;
using Native.Core.ViewModels;

namespace Native;

public partial class MainView : UserControl, IDisposable, IAsyncDisposable
{
    private readonly HttpClient? _httpClient;
    private readonly HttpClient? _authenticationHttpClient;
    private readonly MusifyViewModel _viewModel;
    private bool _initialized;
    private bool _isQueueOpen;
    private bool _isFullScreenQueue;
    private readonly MusicContextMenuController _musicContextMenu;
    private TrackEditorPage? _activeTrackEditor;
    private string _activePageName = "Home";
    private string _previousPageName = "Home";
    private Task? _disposeTask;

    public void SetDesktopHeader(bool integrated, double captionInset)
    {
        TopBar.SetDesktopHeader(integrated, captionInset);
        UpdateLayoutMode();
    }

    public MainView()
        : this(new HttpClient(), new HttpClient(), null)
    {
    }

    public MainView(MusifyViewModel viewModel)
        : this(null, null, viewModel)
    {
    }

    private MainView(HttpClient? httpClient, HttpClient? authenticationHttpClient, MusifyViewModel? viewModel)
    {
        InitializeComponent();
        _httpClient = httpClient;
        _authenticationHttpClient = authenticationHttpClient;

        if (viewModel is not null)
        {
            _viewModel = viewModel;
        }
        else
        {
            var playback = PlaybackFactory.Create();
            try
            {
                var authentication = new AuthenticationService(_authenticationHttpClient!, null, SecureSessionStoreFactory.Create(),
                    AuthenticationRedirectFlowFactory.Create());
                var options = MusifyApiOptions.FromEnvironment();
                var api = new MusifyApiClient(_httpClient!, options, authentication);
                var remoteQueue = new RemoteQueueClient(_httpClient!, options, authentication);
                _viewModel = new MusifyViewModel(api, playback, authentication, remoteQueue,
                    action => Dispatcher.UIThread.Post(action));
            }
            catch (InvalidOperationException)
            {
                _viewModel = new MusifyViewModel(playback);
            }
        }

        DataContext = _viewModel;
        _musicContextMenu = new MusicContextMenuController(this, _viewModel, RequestPlaylistDeletion);
        DesktopNavigation.PageRequested += NavigateToPage;
        NavigationBar.PageRequested += NavigateToPage;
        TopBar.RouteRequested += NavigateToPage;
        TopBar.SearchRequested += OnTopBarSearchRequested;
        PlayerBar.QueueRequested += ToggleQueue;
        PlayerBar.NowPlayingRequested += OpenNowPlaying;
        DesktopQueue.CloseRequested += CloseDesktopQueue;
        FullscreenQueue.CloseRequested += CloseQueuePage;
        _viewModel.NavigationRequested += NavigateToPage;
        _viewModel.UploadRequested += () => NavigateToPage("Upload");
        _viewModel.CreatePlaylistRequested += () => NavigateToPage("PlaylistEditor");
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SizeChanged += (_, _) => UpdateLayoutMode();
        Loaded += OnLoaded;
        NavigateToPage("Home");
    }

    private async void OnLoaded(object? sender, RoutedEventArgs eventArgs)
    {
        UpdateLayoutMode();
        if (_initialized) return;
        _initialized = true;
        await _viewModel.InitializeAsync();
    }

    public void Dispose() => _ = DisposeAsync();

    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeServicesAsync());

    private async Task DisposeServicesAsync()
    {
        _activeTrackEditor?.Dispose();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        try
        {
            await _viewModel.DisposeAsync();
        }
        finally
        {
            _httpClient?.Dispose();
            _authenticationHttpClient?.Dispose();
        }
    }

    private void RequestPlaylistDeletion(Native.Core.Models.Playlist playlist)
    {
        if (DialogHost.Content is not null) return;
        var confirmation = new ConfirmationPanel
        {
            Message = $"Delete playlist ‘{playlist.Name}’ permanently?",
            DataContext = _viewModel
        };

        void Close()
        {
            DialogHost.IsVisible = false;
            DialogHost.Content = null;
            SetDialogBackgroundState(false);
        }

        confirmation.Cancelled += (_, _) => Close();
        confirmation.Confirmed += async (_, _) =>
        {
            Close();
            await _viewModel.DeletePlaylistAsync(playlist.Id);
        };
        DialogHost.Content = confirmation;
        DialogHost.IsVisible = true;
        SetDialogBackgroundState(true);
        confirmation.IsOpen = true;
    }

    private void OpenNowPlaying()
    {
        if (!_viewModel.HasCurrentTrack || NowPlayingHost.Content is not null) return;
        var page = new NowPlayingPage { DataContext = _viewModel };
        page.CloseRequested += CloseNowPlaying;
        NowPlayingHost.Content = page;
        NowPlayingHost.IsVisible = true;
        UpdateLayoutMode();
        page.FocusBackButton();
    }

    private void CloseNowPlaying()
    {
        if (NowPlayingHost.Content is not NowPlayingPage page) return;
        page.CloseRequested -= CloseNowPlaying;
        NowPlayingHost.IsVisible = false;
        NowPlayingHost.Content = null;
        UpdateLayoutMode();
    }

    private void NavigateToPage(string pageName)
    {
        if (_viewModel.IsSignedIn && PageHost.Content is UploadPage { Batch.IsBusy: true }) return;
        CloseNowPlaying();
        if (_activeTrackEditor is { } previousTrackEditor)
        {
            if (PageHost.Content is MusicPage musicPage) musicPage.UnmountInlineEditor(previousTrackEditor);
            if (ReferenceEquals(TrackEditorHost.Content, previousTrackEditor))
            {
                TrackEditorHost.IsVisible = false;
                TrackEditorHost.Content = null;
            }
            _activeTrackEditor = null;
            previousTrackEditor.Dispose();
        }
        if (pageName == "PlaylistEditor")
        {
            DialogHost.Content = new PlaylistEditorPage { DataContext = _viewModel };
            DialogHost.IsVisible = true;
            SetDialogBackgroundState(true);
            return;
        }
        DialogHost.IsVisible = false;
        DialogHost.Content = null;
        SetDialogBackgroundState(false);
        if (pageName == "TrackEditor")
        {
            var editor = new TrackEditorPage { DataContext = _viewModel };
            _activeTrackEditor = editor;
            if (Bounds.Width > 1024 && PageHost.Content is MusicPage musicPage && musicPage.MountInlineEditor(editor))
            {
                TrackEditorHost.Content = null;
                TrackEditorHost.IsVisible = false;
            }
            else
            {
                editor.SetInlineDesktopMode(false);
                TrackEditorHost.Content = editor;
                TrackEditorHost.IsVisible = true;
            }
            UpdateLayoutMode();
            return;
        }
        TrackEditorHost.IsVisible = false;
        TrackEditorHost.Content = null;
        if (pageName == "Account")
        {
            _viewModel.OpenOwnProfileCommand.Execute(null);
            return;
        }
        if (pageName == "Queue" && Bounds.Width <= 1024)
        {
            _previousPageName = _activePageName;
            _activePageName = pageName;
            FullscreenQueue.DataContext = _viewModel;
            _isFullScreenQueue = true;
            FullscreenQueue.IsVisible = true;
            UpdateLayoutMode();
            return;
        }

        if (pageName != "Queue")
        {
            _previousPageName = _activePageName;
        }

        _activePageName = pageName;
        _isFullScreenQueue = false;
        FullscreenQueue.IsVisible = false;
        TopBar.SetPage(pageName);

        Control page = pageName switch
        {
            "Search" => new SearchPage(),
            "Explore" => new ExplorePage(),
            "Albums" => new AlbumsPage(),
            "Library" => new LibraryPage(),
            "Favorites" => new FavoritesPage(),
            "Music" => new MusicPage(),
            "Upload" => new UploadPage(),
            "PlaylistEditor" => new PlaylistEditorPage(),
            "AlbumEditor" => new AlbumEditorPage(),
            "TrackEditor" => new TrackEditorPage(),
            "Collection" => new CollectionDetailPage(),
            "Queue" => new QueuePanel(),
            "Account" => new AccountPanel(),
            "UserProfile" => new UserProfilePage(),
            _ => new HomePage()
        };
        page.DataContext = _viewModel;
        PageHost.Content = page;
        if (page is UploadPage uploadPage) uploadPage.EditorVisibilityChanged += UpdateLayoutMode;

        if (page is QueuePanel queuePage)
        {
            queuePage.SetResponsiveMode(Bounds.Width <= 1024);
            queuePage.CloseRequested += CloseQueuePage;
        }

        if (page is ExplorePage explorePage)
        {
            explorePage.GenreSelected += genre =>
            {
                _viewModel.Search.SelectedGenre = genre;
                _viewModel.SearchText = string.Empty;
                NavigateToPage("Search");
                _viewModel.Search.SearchCommand.Execute(null);
            };
        }

        if (page is LibraryPage libraryPage)
        {
            libraryPage.PageRequested += NavigateToPage;
        }

        NavigationBar.SetActivePage(pageName);
        DesktopNavigation.SetActivePage(pageName);
        UpdateLayoutMode();
    }

    private void OnTopBarRouteRequested(string pageName) => NavigateToPage(pageName);

    private void SetDialogBackgroundState(bool isOpen)
    {
        foreach (var control in new Control[] { Workspace, DesktopNavigation, NavigationBar, TopBar, PlayerBar })
        {
            control.IsHitTestVisible = !isOpen;
            control.Effect = isOpen ? new BlurEffect { Radius = 3 } : null;
        }
    }

    private void OnTopBarSearchRequested()
    {
        _viewModel.Search.SelectedGenre = null;
        NavigateToPage("Search");
        _viewModel.Search.SearchCommand.Execute(null);
    }

    private void ToggleQueue()
    {
        if (Bounds.Width > 1024 && _viewModel.HasCurrentTrack && _viewModel.IsSignedIn)
        {
            _isQueueOpen = !_isQueueOpen;
            UpdateLayoutMode();
            return;
        }

        NavigateToPage("Queue");
    }

    private void CloseDesktopQueue()
    {
        _isQueueOpen = false;
        UpdateLayoutMode();
    }

    private void CloseQueuePage() => NavigateToPage(_previousPageName);

    private void UpdateLayoutMode()
    {
        var isDesktop = Bounds.Width > 1024;
        var isCompact = Bounds.Width <= 600;
        var hasPlayer = _viewModel.HasCurrentTrack;
        var isFullScreenQueue = _isFullScreenQueue || NowPlayingHost.Content is not null;

        if (_isFullScreenQueue && isDesktop)
        {
            _isFullScreenQueue = false;
            isFullScreenQueue = NowPlayingHost.Content is not null;
            _isQueueOpen = true;
            FullscreenQueue.IsVisible = false;
        }

        RootGrid.ColumnDefinitions[0].Width = isDesktop ? new GridLength(288) : new GridLength(0);
        RootGrid.RowDefinitions[0].Height = new GridLength(isDesktop ? 94 : 72);
        RootGrid.RowDefinitions[2].Height = isDesktop
            ? new GridLength(hasPlayer ? 16 : 0)
            : new GridLength(hasPlayer ? (isCompact ? 72 : 112) : 0);
        RootGrid.RowDefinitions[3].Height = isDesktop
            ? new GridLength(hasPlayer ? 112 : 0)
            : new GridLength(hasPlayer || !isCompact ? 16 : 0);
        RootGrid.RowDefinitions[4].Height = isDesktop
            ? new GridLength(16)
            : new GridLength(isCompact ? 72 : 80);

        Grid.SetRow(PlayerBar, isDesktop ? 3 : 2);
        DesktopNavigation.IsVisible = isDesktop && !isFullScreenQueue;
        NavigationBar.IsVisible = !isDesktop && !isFullScreenQueue;
        TopBar.IsVisible = !isFullScreenQueue;
        Workspace.IsVisible = !isFullScreenQueue;
        PlayerBar.IsVisible = hasPlayer && !isFullScreenQueue;
        Workspace.Classes.Set("mobile", !isDesktop);
        var fullScreenEditor = !isDesktop && (_activePageName == "AlbumEditor" || PageHost.Content is UploadPage { HasFiles: true });
        Grid.SetRow(Workspace, fullScreenEditor ? 0 : 1);
        Grid.SetRowSpan(Workspace, fullScreenEditor ? 5 : 1);
        if (fullScreenEditor)
        {
            TopBar.IsVisible = false;
            NavigationBar.IsVisible = false;
            PlayerBar.IsVisible = false;
        }
        TrackEditorHost.Width = isDesktop ? Math.Min(500, Workspace.Bounds.Width) : double.NaN;
        TrackEditorHost.HorizontalAlignment = isDesktop ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Stretch;
        TrackEditorHost.Margin = isDesktop ? new Thickness(0, 0, 16, 0) : new Thickness(0);
        Grid.SetRow(TrackEditorHost, isDesktop ? 1 : 0);
        Grid.SetRowSpan(TrackEditorHost, isDesktop ? 1 : 5);
        Grid.SetColumn(TrackEditorHost, isDesktop ? 1 : 0);
        Grid.SetColumnSpan(TrackEditorHost, isDesktop ? 1 : 2);
        if (_activeTrackEditor is { } trackEditor)
        {
            if (isDesktop && PageHost.Content is MusicPage musicPage)
            {
                if (!ReferenceEquals(musicPage.InlineEditor, trackEditor))
                {
                    if (ReferenceEquals(TrackEditorHost.Content, trackEditor)) TrackEditorHost.Content = null;
                    musicPage.MountInlineEditor(trackEditor);
                }
                TrackEditorHost.IsVisible = false;
                trackEditor.SetInlineDesktopMode(true);
            }
            else
            {
                if (PageHost.Content is MusicPage compactMusicPage) compactMusicPage.UnmountInlineEditor(trackEditor);
                if (!ReferenceEquals(TrackEditorHost.Content, trackEditor)) TrackEditorHost.Content = trackEditor;
                TrackEditorHost.IsVisible = true;
                trackEditor.SetInlineDesktopMode(false);
            }
            trackEditor.SetResponsiveMode(!isDesktop);
        }
        TopBar.SetResponsiveMode(!isDesktop);
        DesktopQueue.IsVisible = isDesktop && _isQueueOpen && hasPlayer && _viewModel.IsSignedIn && !isFullScreenQueue;
        Workspace.Margin = DesktopQueue.IsVisible
            ? new Thickness(0, 0, 317, 0)
            : isDesktop
                ? new Thickness(0, 0, 16, 0)
                : new Thickness(0);
        PlayerBar.Margin = isDesktop ? new Thickness(0, 0, 16, 0) : new Thickness(16, 0, 16, 0);
        PlayerBar.SetApplicationWidth(Bounds.Width);
        DesktopQueue.SetResponsiveMode(false);
        FullscreenQueue.SetResponsiveMode(!isDesktop);
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(MusifyViewModel.HasCurrentTrack) or nameof(MusifyViewModel.IsSignedIn))
        {
            UpdateLayoutMode();
        }
    }
}
