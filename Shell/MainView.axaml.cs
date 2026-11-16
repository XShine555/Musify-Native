using Avalonia;
using Native.Core.Features.Player;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Native.Pages;
using Native.Features.Home;
using Native.Features.Profile;
using Native.Core.PlayBack;
using Native.Core.Features.Collections;
using Native.Core.Features.Profile;
using Native.PlayBack;
using Native.Shared.Components;
using Native.Core.Services;
using Native.App;
using Native.Core.ViewModels;
using Native.Core.Features.Editors;

namespace Native.Shell;

public partial class MainView : UserControl, IDisposable, IAsyncDisposable
{
    private readonly AppComposition _composition;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogService;
    private readonly MusifyViewModel _viewModel;
    private bool _initialized;
    private bool _isQueueOpen;
    private bool _isFullScreenQueue;
    private readonly MusicContextMenuController _musicContextMenu;
    private TrackEditorPage? _activeTrackEditor;
    private Task? _disposeTask;

    public void SetDesktopHeader(bool integrated, double captionInset)
    {
        TopBar.SetDesktopHeader(integrated, captionInset);
        UpdateLayoutMode();
    }

    public MainView(AppComposition composition)
    {
        InitializeComponent();
        _composition = composition;
        _composition.AttachView(this);
        _viewModel = composition.ViewModel;
        _navigation = composition.NavigationService;
        _dialogService = composition.DialogService;

        DataContext = _viewModel;
        _musicContextMenu = new MusicContextMenuController(this, _viewModel, _dialogService);
        DesktopNavigation.PageRequested += RequestNavigation;
        NavigationBar.PageRequested += RequestNavigation;
        TopBar.RouteRequested += RequestNavigation;
        TopBar.SearchRequested += OnTopBarSearchRequested;
        PlayerBar.QueueRequested += ToggleQueue;
        PlayerBar.NowPlayingRequested += OpenNowPlaying;
        DesktopQueue.CloseRequested += CloseDesktopQueue;
        FullscreenQueue.CloseRequested += CloseQueuePage;
        _navigation.NavigationRequested += OnNavigationRequested;
        _navigation.SetGuard(CanNavigate);
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SizeChanged += (_, _) => UpdateLayoutMode();
        Loaded += OnLoaded;
        RenderRoute(_navigation.CurrentRoute);
        DetachedFromVisualTree += OnDetachedFromVisualTree;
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
        _navigation.NavigationRequested -= OnNavigationRequested;
        _navigation.SetGuard(null);
        _musicContextMenu.Dispose();
        CloseNowPlaying();
        if (_activeTrackEditor is { } trackEditor)
        {
            if (PageHost.Content is MusicPage musicPage) musicPage.UnmountInlineEditor(trackEditor);
            if (ReferenceEquals(TrackEditorHost.Content, trackEditor)) TrackEditorHost.Content = null;
            _activeTrackEditor = null;
            trackEditor.Dispose();
        }
        DialogHost.Content = null;
        DialogHost.IsVisible = false;
        SetDialogBackgroundState(false);
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        await _composition.DisposeAsync();
    }

    private async void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
    {
        try { await DisposeAsync(); }
        catch (Exception error) { System.Diagnostics.Trace.WriteLine($"Native host cleanup: {error.GetType().Name}."); }
    }

    private void OpenNowPlaying()
    {
        if (!_viewModel.Player.HasCurrentTrack || NowPlayingHost.Content is not null) return;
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

    private bool CanNavigate(NativeRoute route) =>
        DialogHost.Content is not ConfirmationPanel &&
        !(_viewModel.IsSignedIn && _navigation.CurrentRoute == NativeRoute.Upload && PageHost.Content is UploadPage { Batch.IsBusy: true });

    private void RequestNavigation(NativeRoute route) => _navigation.Navigate(route);

    private void OnNavigationRequested(NativeRoute route)
    {
        if (route == NativeRoute.Account)
        {
            if (_viewModel.CurrentAccountId is { } userId)
                _ = _viewModel.Profile.LoadUserProfileAsync(userId);
            else
                _ = _viewModel.SignInCommand.ExecuteAsync();
            return;
        }
        RenderRoute(route);
    }

    private void RenderRoute(NativeRoute pageRoute)
    {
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
        if (pageRoute == NativeRoute.PlaylistEditor)
        {
            DialogHost.Content = new PlaylistEditorPage { FilePickerService = _composition.FilePickerService, DataContext = _viewModel.Library };
            DialogHost.IsVisible = true;
            SetDialogBackgroundState(true);
            return;
        }
        DialogHost.IsVisible = false;
        DialogHost.Content = null;
        SetDialogBackgroundState(false);
        if (pageRoute == NativeRoute.TrackEditor)
        {
            var editor = new TrackEditorPage { FilePickerService = _composition.FilePickerService, DataContext = _viewModel.Library };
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
        if (pageRoute == NativeRoute.Queue && Bounds.Width <= 1024)
        {
            FullscreenQueue.DataContext = _viewModel;
            _isFullScreenQueue = true;
            FullscreenQueue.IsVisible = true;
            UpdateLayoutMode();
            return;
        }

        _isFullScreenQueue = false;
        FullscreenQueue.IsVisible = false;
        TopBar.SetPage(pageRoute);

        Control page = pageRoute switch
        {
            NativeRoute.Search => new SearchPage(),
            NativeRoute.Explore => new ExplorePage(),
            NativeRoute.Albums => new AlbumsPage(),
            NativeRoute.Library => new LibraryPage(),
            NativeRoute.Favorites => new FavoritesPage(),
            NativeRoute.Music => new MusicPage(),
            NativeRoute.Upload => new UploadPage { FilePickerService = _composition.FilePickerService },
            NativeRoute.AlbumEditor => new AlbumEditorPage { FilePickerService = _composition.FilePickerService },
            NativeRoute.Collection => new CollectionDetailPage(),
            NativeRoute.Queue => new QueuePanel(),
            NativeRoute.UserProfile => new UserProfilePage(),
            _ => new HomePage()
        };
        page.DataContext = page switch
        {
            UserProfilePage => new UserProfilePageViewModel(_viewModel.Profile),
            CollectionDetailPage => new CollectionDetailViewModel(_viewModel.Library, _viewModel.ExploreTracks, _viewModel.ExploreCommand),
            HomePage => _viewModel.Home,
            UploadPage => new UploadViewModel(_viewModel.Library),
            LibraryPage or AlbumEditorPage or
                PlaylistEditorPage or TrackEditorPage => _viewModel.Library,
            _ => _viewModel
        };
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
                _navigation.Navigate(NativeRoute.Search);
                _viewModel.Search.SearchCommand.Execute(null);
            };
        }

        if (page is LibraryPage libraryPage)
        {
            libraryPage.PageRequested += RequestNavigation;
        }

        NavigationBar.SetActivePage(pageRoute);
        DesktopNavigation.SetActivePage(pageRoute);
        UpdateLayoutMode();
    }

    internal void SetDialogBackgroundState(bool isOpen)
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
        _navigation.Navigate(NativeRoute.Search);
        _viewModel.Search.SearchCommand.Execute(null);
    }

    private void ToggleQueue()
    {
        if (Bounds.Width > 1024 && _viewModel.Player.HasCurrentTrack && _viewModel.IsSignedIn)
        {
            _isQueueOpen = !_isQueueOpen;
            UpdateLayoutMode();
            return;
        }

        _navigation.Navigate(NativeRoute.Queue);
    }

    private void CloseDesktopQueue()
    {
        _isQueueOpen = false;
        UpdateLayoutMode();
    }

    private void CloseQueuePage() => _navigation.GoBack();

    private void UpdateLayoutMode()
    {
        var isDesktop = Bounds.Width > 1024;
        var isCompact = Bounds.Width <= 600;
        var hasPlayer = _viewModel.Player.HasCurrentTrack;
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
        var fullScreenEditor = !isDesktop && (_navigation.CurrentRoute == NativeRoute.AlbumEditor || PageHost.Content is UploadPage { HasFiles: true });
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
        if (eventArgs.PropertyName is nameof(PlayerViewModel.HasCurrentTrack) or nameof(MusifyViewModel.IsSignedIn))
        {
            UpdateLayoutMode();
        }
    }
}
