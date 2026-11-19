using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Musify.Native.App;
using Musify.Native.Core.Features.Collections;
using Musify.Native.Core.Features.Editors;
using Musify.Native.Core.Features.Player;
using Musify.Native.Core.Features.Profile;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Features.Editors;
using Musify.Native.Features.Home;
using Musify.Native.Features.Music;
using Musify.Native.Features.Player;
using Musify.Native.Features.Profile;
using Musify.Native.PlayBack;
using Musify.Native.Shared.Components;

namespace Musify.Native.Shell
{
    public partial class MainView : UserControl, IAsyncDisposable
    {
        readonly AppComposition _composition;

        readonly INavigationService _navigation;

        readonly IDialogService _dialogService;

        readonly MusifyViewModel _viewModel;

        bool _initialized;

        bool _isQueueOpen;

        bool _isFullScreenQueue;

        readonly MusicContextMenuController _musicContextMenu;

        TrackEditorPage? _activeTrackEditor;

        Task? _disposeTask;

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

        void OnLoaded(object? sender, RoutedEventArgs eventArgs)
        {
            UpdateLayoutMode();

            if (_initialized)
                return;

            _initialized = true;
            EventTask.RunTraced(
                "Native initialization",
                () => _viewModel.InitializeAsync(cancellationToken: CancellationToken.None));
        }

        public ValueTask DisposeAsync() => new ValueTask(_disposeTask ??= DisposeServicesAsync());

        async Task DisposeServicesAsync()
        {
            _navigation.NavigationRequested -= OnNavigationRequested;
            _navigation.SetGuard(null);
            _musicContextMenu.Dispose();

            CloseNowPlaying();

            var trackEditor = _activeTrackEditor;
            if (trackEditor != null)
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
            SetDialogBackgroundState(isOpen: false);
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            await _composition.DisposeAsync();
        }

        void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
        {
            EventTask.RunTraced("Native host cleanup", () => DisposeAsync().AsTask());
        }

        void OpenNowPlaying()
        {
            if (!_viewModel.Player.HasCurrentTrack || NowPlayingHost.Content != null)
                return;

            var page = new NowPlayingPage { DataContext = _viewModel };
            page.CloseRequested += CloseNowPlaying;
            NowPlayingHost.Content = page;
            NowPlayingHost.IsVisible = true;
            UpdateLayoutMode();
            page.FocusBackButton();
        }

        void CloseNowPlaying()
        {
            if (NowPlayingHost.Content is not NowPlayingPage page)
                return;

            page.CloseRequested -= CloseNowPlaying;
            NowPlayingHost.IsVisible = false;
            NowPlayingHost.Content = null;
            UpdateLayoutMode();
        }

        void OnTopBarSearchRequested()
        {
            _viewModel.Search.SelectedGenre = null;
            _navigation.Navigate(NativeRoute.Search, recordHistory: true);
            _viewModel.Search.SearchCommand.Execute(null);
        }

        void ToggleQueue()
        {
            if (Bounds.Width > 1024 && _viewModel.Player.HasCurrentTrack && _viewModel.IsSignedIn)
            {
                _isQueueOpen = !_isQueueOpen;
                UpdateLayoutMode();
                return;
            }

            _navigation.Navigate(NativeRoute.Queue, recordHistory: true);
        }

        void CloseDesktopQueue()
        {
            _isQueueOpen = false;
            UpdateLayoutMode();
        }

        void CloseQueuePage() => _navigation.GoBack();

        /// <summary>
        /// Applies the shell state. Breakpoint placement and spacing are styles keyed on the viewport classes and on the
        /// state classes set here (<c>mobile</c>, <c>queue-open</c>, <c>fullscreen-editor</c>); this method only sets those
        /// classes, the visibility of each shell region, and the grid row heights, which styles cannot set.
        /// </summary>
        void UpdateLayoutMode()
        {
            var isDesktop = Bounds.Width > 1024;
            var isCompact = Bounds.Width <= 600;
            var hasPlayer = _viewModel.Player.HasCurrentTrack;
            var isFullScreenQueue = _isFullScreenQueue || NowPlayingHost.Content != null;

            if (_isFullScreenQueue && isDesktop)
            {
                _isFullScreenQueue = false;
                isFullScreenQueue = NowPlayingHost.Content != null;
                _isQueueOpen = true;
                FullscreenQueue.IsVisible = false;
            }

            var fullScreenEditor = !isDesktop
                && (_navigation.CurrentRoute == NativeRoute.AlbumEditor
                    || (PageHost.Content is UploadPage uploadPage && uploadPage.HasFiles));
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

        void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(PlayerViewModel.HasCurrentTrack)
                || eventArgs.PropertyName == nameof(MusifyViewModel.IsSignedIn))
            {
                UpdateLayoutMode();
            }
        }
    }
}
