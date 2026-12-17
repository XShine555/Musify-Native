using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Extensions.Logging;
using Musify.Native.App;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Editors;
using Musify.Native.Pages.Music;
using Musify.Native.Pages.Player;
using Musify.Native.PlayBack;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Artwork;
using Musify.Native.Shared.Components.Navigation;
using Musify.Native.Shared.Components.PlayBack;
using Musify.Native.Shared.Components.Tracks;
using Musify.Native.Shell.Services;

namespace Musify.Native.Shell
{
    public partial class MainView : UserControl, IAsyncDisposable, IDialogBackdrop, ITopLevelProvider
    {
        // Panel state the shell styles select on, next to the viewport classes of ViewportClasses.
        const string QueueDockedClass = "queue-docked";

        const string QueuePageClass = "queue-page";

        const string NowPlayingClass = "now-playing";

        readonly AppComposition _composition;

        readonly INavigationService _navigation;

        readonly ShellServices _shellServices;

        readonly PageViewFactory _pageViews;

        readonly IDialogService _dialogService;

        readonly MusifyViewModel _viewModel;

        readonly MusicContextMenuController _musicContextMenu;

        bool _initialized;

        TrackEditorPage? _activeTrackEditor;

        Task? _disposeTask;

        public MainView(AppComposition composition)
        {
            InitializeComponent();
            _composition = composition;
            _shellServices = composition.ShellServicesFactory.Create(this);
            _viewModel = composition.ViewModel;
            _navigation = composition.NavigationService;
            _dialogService = _shellServices.DialogService;
            _pageViews = new PageViewFactory(
                composition.PageViewModels,
                _shellServices.FilePickerService,
                _viewModel.Background,
                _viewModel.Shell);

            DataContext = _viewModel;
            ArtworkImage.SetLoader(this, composition.ArtworkLoader);
            _musicContextMenu = new MusicContextMenuController(this, _viewModel, _dialogService);

            DesktopNavigation.PageRequested += RequestNavigation;
            var layoutPreferences = composition.LayoutPreferences;
            DesktopNavigation.RestoreCollapsedState(layoutPreferences.IsSidebarCollapsed);
            DesktopNavigation.CollapsedChanged += layoutPreferences.SaveSidebarCollapsed;

            NavigationBar.PageRequested += RequestNavigation;
            NavigationBar.SetAccount(_viewModel.Account.IsSignedIn, _viewModel.Account.IsAdministrator);
            TopBar.RouteRequested += RequestNavigation;
            TopBar.SearchRequested += OnTopBarSearchRequested;
            PlayerBar.QueueRequested += ToggleQueue;
            PlayerBar.NowPlayingRequested += OpenNowPlaying;
            DesktopQueue.CloseRequested += CloseDesktopQueue;
            FullscreenQueue.CloseRequested += CloseQueuePage;
            _navigation.NavigationRequested += RenderRoute;
            _navigation.AddGuard(this);
            _viewModel.Search.PropertyChanged += OnSearchPropertyChanged;
            _viewModel.Account.PropertyChanged += OnAccountPropertyChanged;
            AttachAdminEditors();
            _viewModel.Player.PropertyChanged += OnWindowTitleChanged;
            Loaded += OnLoaded;

            RenderRoute(_navigation.CurrentRoute);
            DetachedFromVisualTree += OnDetachedFromVisualTree;
        }

        public IDialogService DialogService => _dialogService;

        public ILogger Logger => _composition.Logger;

        public void SetCaptionInset(double captionInset) => TopBar.SetCaptionInset(captionInset);

        public ValueTask DisposeAsync() => new ValueTask(_disposeTask ??= DisposeServicesAsync());

        TopLevel? ITopLevelProvider.GetTopLevel() => TopLevel.GetTopLevel(this);

        void OnLoaded(object? sender, RoutedEventArgs eventArgs)
        {
            UpdateWindowTitle();

            if (_initialized)
                return;

            _initialized = true;
            _viewModel.Background.Run(_viewModel.Session.InitializeAsync, "Native initialization");
            _viewModel.Background.Run(_viewModel.PlayBack.PrepareAudioAsync, "Prepare audio engine");
        }

        async Task DisposeServicesAsync()
        {
            _navigation.NavigationRequested -= RenderRoute;
            _navigation.RemoveGuard(this);
            _musicContextMenu.Dispose();

            CloseNowPlaying();
            ReleasePage();

            var trackEditor = _activeTrackEditor;
            if (trackEditor != null)
            {
                if (ReferenceEquals(TrackEditorHost.Content, trackEditor))
                    TrackEditorHost.Content = null;
                _activeTrackEditor = null;
                trackEditor.Dispose();
            }

            DialogHost.Content = null;
            DialogHost.IsVisible = false;
            UploadDialogHost.Content = null;
            SetDialogBackgroundState(isOpen: false);
            _viewModel.Search.PropertyChanged -= OnSearchPropertyChanged;
            _viewModel.Account.PropertyChanged -= OnAccountPropertyChanged;
            DetachAdminEditors();
            _viewModel.Player.PropertyChanged -= OnWindowTitleChanged;
            _shellServices.DialogService.Dispose();
            await _composition.DisposeAsync();
        }

        void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs eventArgs)
        {
            EventTask.Run(() => DisposeAsync().AsTask(), _composition.Logger, "Native host cleanup");
        }

        void OpenNowPlaying()
        {
            if (!_viewModel.Player.HasCurrentTrack || NowPlayingHost.Content != null)
                return;

            var page = new NowPlayingPage { DataContext = _viewModel };
            page.CloseRequested += CloseNowPlaying;
            NowPlayingHost.Content = page;
            NowPlayingHost.IsVisible = true;
            RootGrid.Classes.Set(NowPlayingClass, true);
            UpdateWindowTitle();
            page.FocusBackButton();
        }

        void CloseNowPlaying()
        {
            if (NowPlayingHost.Content is not NowPlayingPage page)
                return;

            page.CloseRequested -= CloseNowPlaying;
            NowPlayingHost.IsVisible = false;
            NowPlayingHost.Content = null;
            RootGrid.Classes.Set(NowPlayingClass, false);
            UpdateWindowTitle();
        }

        void OnTopBarSearchRequested()
        {
            _viewModel.Search.SelectedGenre = null;
            _navigation.Navigate(NativeRoute.Search, recordHistory: true);
            _viewModel.Search.SearchCommand.Execute(null);
        }

        // Wide windows dock the queue beside the page; otherwise the queue is a page of its own.
        void ToggleQueue()
        {
            if (ViewportClasses.IsWide(RootGrid) && _viewModel.Player.HasCurrentTrack && _viewModel.Account.IsSignedIn)
            {
                SetDesktopQueueOpen(!IsQueueShown);
                return;
            }

            _navigation.Navigate(NativeRoute.Queue, recordHistory: true);
        }

        bool IsQueueShown => RootGrid.Classes.Contains(QueueDockedClass) || RootGrid.Classes.Contains(QueuePageClass);

        void CloseDesktopQueue() => SetDesktopQueueOpen(false);

        void SetDesktopQueueOpen(bool isOpen)
        {
            RootGrid.Classes.Set(QueueDockedClass, isOpen);
            if (!isOpen)
                RootGrid.Classes.Set(QueuePageClass, false);
        }

        void CloseQueuePage() => _navigation.GoBack();

        void OnSearchPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(SearchViewModel.Query))
                UpdateWindowTitle();
        }

        void OnAccountPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(AccountViewModel.IsSignedIn))
                NavigationBar.SetAccount(_viewModel.Account.IsSignedIn, _viewModel.Account.IsAdministrator);

            if (eventArgs.PropertyName == nameof(AccountViewModel.IsAdministrator))
            {
                NavigationBar.SetAccount(_viewModel.Account.IsSignedIn, _viewModel.Account.IsAdministrator);
                if (!_viewModel.Account.IsAdministrator && _navigation.CurrentRoute.IsAdministration())
                    _navigation.Navigate(NativeRoute.Home, recordHistory: false);
            }
        }
    }
}
