using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Native.App;
using Native.Core.Features.Collections;
using Native.Core.Features.Editors;
using Native.Core.Features.Player;
using Native.Core.Features.Profile;
using Native.Core.PlayBack;
using Native.Core.Services.Navigation;
using Native.Core.Services.Ui;
using Native.Core.ViewModels;
using Native.Features.Editors;
using Native.Features.Home;
using Native.Features.Music;
using Native.Features.Player;
using Native.Features.Profile;
using Native.PlayBack;
using Native.Shared.Components;

namespace Native.Shell
{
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

            if (_initialized)
                return;

            _initialized = true;
            await _viewModel.InitializeAsync(cancellationToken: CancellationToken.None);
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
                if (PageHost.Content is MusicPage musicPage)
                    musicPage.UnmountInlineEditor(trackEditor);
                if (ReferenceEquals(TrackEditorHost.Content, trackEditor))
                    TrackEditorHost.Content = null;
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
            try
            {
                await DisposeAsync();
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine($"Native host cleanup: {error.GetType().Name}.");
            }
        }

        private void OpenNowPlaying()
        {
            if (!_viewModel.Player.HasCurrentTrack || NowPlayingHost.Content is not null)
                return;

            var page = new NowPlayingPage { DataContext = _viewModel };
            page.CloseRequested += CloseNowPlaying;
            NowPlayingHost.Content = page;
            NowPlayingHost.IsVisible = true;
            UpdateLayoutMode();
            page.FocusBackButton();
        }

        private void CloseNowPlaying()
        {
            if (NowPlayingHost.Content is not NowPlayingPage page)
                return;

            page.CloseRequested -= CloseNowPlaying;
            NowPlayingHost.IsVisible = false;
            NowPlayingHost.Content = null;
            UpdateLayoutMode();
        }

        private void OnTopBarSearchRequested()
        {
            _viewModel.Search.SelectedGenre = null;
            _navigation.Navigate(NativeRoute.Search, recordHistory: true);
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

            _navigation.Navigate(NativeRoute.Queue, recordHistory: true);
        }

        private void CloseDesktopQueue()
        {
            _isQueueOpen = false;
            UpdateLayoutMode();
        }

        private void CloseQueuePage() => _navigation.GoBack();

        /// <summary>
        /// Applies the shell state. Breakpoint placement and spacing are styles keyed on the viewport classes and on the
        /// state classes set here (<c>mobile</c>, <c>queue-open</c>, <c>fullscreen-editor</c>); this method only sets those
        /// classes, the visibility of each shell region, and the grid row heights, which styles cannot set.
        /// </summary>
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

            var fullScreenEditor = !isDesktop
                && (_navigation.CurrentRoute == NativeRoute.AlbumEditor
                    || PageHost.Content is UploadPage { HasFiles: true });
            var queueOpen = isDesktop && _isQueueOpen && hasPlayer && _viewModel.IsSignedIn && !isFullScreenQueue;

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

            DesktopNavigation.IsVisible = isDesktop && !isFullScreenQueue;
            NavigationBar.IsVisible = !isDesktop && !isFullScreenQueue && !fullScreenEditor;
            TopBar.IsVisible = !isFullScreenQueue && !fullScreenEditor;
            Workspace.IsVisible = !isFullScreenQueue;
            PlayerBar.IsVisible = hasPlayer && !isFullScreenQueue && !fullScreenEditor;
            DesktopQueue.IsVisible = queueOpen;
            Workspace.Classes.Set("mobile", !isDesktop);
            Workspace.Classes.Set("queue-open", queueOpen);
            Workspace.Classes.Set("fullscreen-editor", fullScreenEditor);
            PlayerBar.Classes.Set("mobile", !isDesktop);

            ApplyTrackEditorLayout(isDesktop);
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName is nameof(PlayerViewModel.HasCurrentTrack) or nameof(MusifyViewModel.IsSignedIn))
            {
                UpdateLayoutMode();
            }
        }
    }
}
