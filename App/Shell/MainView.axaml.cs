using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Extensions.Logging;
using Musify.Native.App;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Pages.Search;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Admin.Common;
using Musify.Native.Pages.Player;
using Musify.Native.PlayBack;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Artwork;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Navigation;
using Musify.Native.Shared.Components.PlayBack;
using Musify.Native.Shared.Components.Tracks;
using Musify.Native.Shell.Services;

namespace Musify.Native.Shell
{
    public partial class MainView : UserControl, IAsyncDisposable, ITopLevelProvider
    {
        const string QueueDockedClass = "queue-docked";

        const string QueuePageClass = "queue-page";

        const string NowPlayingClass = "now-playing";

        readonly AppComposition _composition;

        readonly INavigationService _navigation;

        readonly ShellServices _shellServices;

        readonly PageViewFactory _pageViews;

        readonly AvaloniaDialogService _dialogService;

        readonly DialogStack _dialogs;

        readonly RouteDialogOverlay _routeDialogOverlay;

        readonly AdminDialogs _adminDialogs;

        readonly MusifyViewModel _viewModel;

        readonly MusicContextMenuController _musicContextMenu;

        readonly IPageTransition? _detailTransition = MotionSettings.ArePageTransitionsEnabled ? CompositionPageTransition.SharedAxis() : null;

        readonly IPageTransition? _topLevelTransition =
            MotionSettings.ArePageTransitionsEnabled ? CompositionPageTransition.CrossFade() : null;

        bool _initialized;

        Control? _routeDialog;

        Task? _disposeTask;

        public MainView(AppComposition composition)
        {
            InitializeComponent();
            if (OperatingSystem.IsAndroid())
                Classes.Add("touch-input");
            _composition = composition;
            _dialogs = new DialogStack(DialogHost);
            _dialogs.Changed += OnDialogsChanged;
            _shellServices = composition.ShellServicesFactory.Create(this);
            _viewModel = composition.ViewModel;
            _navigation = composition.NavigationService;
            _dialogService = _shellServices.DialogService;
            _routeDialogOverlay = new RouteDialogOverlay(_navigation);
            _pageViews = new PageViewFactory(
                composition.PageViewModels,
                _navigation,
                _dialogs,
                _shellServices.FilePickerService,
                _viewModel.Background,
                _viewModel.Shell);

            DataContext = _viewModel;
            NowPlayingHost.PageTransition = MotionSettings.ArePageTransitionsEnabled
                ? CompositionPageTransition.Sheet()
                : null;
            ArtworkImage.SetLoader(this, composition.ArtworkLoader);
            _musicContextMenu = new MusicContextMenuController(this, _viewModel.MusicMenu, _dialogService);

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
            FullscreenQueue.CloseRequested += () => _navigation.GoBackOrHome();
            _navigation.NavigationRequested += RenderRoute;
            _navigation.AddGuard(_dialogService);
            _viewModel.Search.PropertyChanged += OnSearchPropertyChanged;
            _viewModel.Account.PropertyChanged += OnAccountPropertyChanged;
            _adminDialogs = new AdminDialogs(
                _viewModel.Admin,
                _dialogs,
                _shellServices.FilePickerService,
                _viewModel.Background,
                _viewModel.Shell);
            _viewModel.Player.PropertyChanged += OnWindowTitleChanged;
            Loaded += OnLoaded;
            ActualThemeVariantChanged += (_, _) => ApplySystemBarColor();

            RenderRoute(_navigation.CurrentRoute);
            DetachedFromVisualTree += OnDetachedFromVisualTree;
        }

        public IDialogService DialogService => _dialogService;

        public DialogStack Dialogs => _dialogs;

        public ILogger Logger => _composition.Logger;

        public void SetCaptionInset(double captionInset) => TopBar.SetCaptionInset(captionInset);

        public ValueTask DisposeAsync() => new ValueTask(_disposeTask ??= DisposeServicesAsync());

        TopLevel? ITopLevelProvider.GetTopLevel() => TopLevel.GetTopLevel(this);

        void OnLoaded(object? sender, RoutedEventArgs eventArgs)
        {
            UpdateWindowTitle();
            AttachBackRequest();
            ApplySystemBarColor();

            if (_initialized)
                return;

            _initialized = true;
            NavigationBar.PropertyChanged += OnNavigationBarPropertyChanged;
            _viewModel.Background.Run(_viewModel.Session.InitializeAsync, "Native initialization");
            _viewModel.Background.Run(_viewModel.PlayBack.PrepareAudioAsync, "Prepare audio engine");
        }

        TopLevel? _backTopLevel;

        void AttachBackRequest()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null || ReferenceEquals(topLevel, _backTopLevel))
                return;

            if (_backTopLevel != null)
                _backTopLevel.BackRequested -= OnBackRequested;

            _backTopLevel = topLevel;
            topLevel.BackRequested += OnBackRequested;
        }

        void OnBackRequested(object? sender, RoutedEventArgs eventArgs) =>
            eventArgs.Handled = TryCloseOverlay() || _navigation.GoBackOrHome();

        bool TryCloseOverlay() =>
            OptionSheet.CloseActive()
            || _dialogs.TryDismiss()
            || TryCloseNowPlaying()
            || (PageHost.Content is Control page
                && page.DataContext is IDismissibleOverlay overlay
                && overlay.TryDismiss());

        bool TryCloseNowPlaying()
        {
            if (NowPlayingHost.Content == null)
                return false;

            CloseNowPlaying();

            return true;
        }

        async Task DisposeServicesAsync()
        {
            _navigation.NavigationRequested -= RenderRoute;
            if (_backTopLevel != null)
                _backTopLevel.BackRequested -= OnBackRequested;
            _navigation.RemoveGuard(_dialogService);
            _musicContextMenu.Dispose();

            CloseNowPlaying();
            TopBar.SetPageSubtitle(null);
            CloseRouteDialog();
            _viewModel.Search.PropertyChanged -= OnSearchPropertyChanged;
            _viewModel.Account.PropertyChanged -= OnAccountPropertyChanged;
            _adminDialogs.Dispose();
            _viewModel.Player.PropertyChanged -= OnWindowTitleChanged;
            _dialogService.Dispose();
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

            var page = new NowPlayingPage { DataContext = _viewModel.NowPlaying };
            page.CloseRequested += CloseNowPlaying;
            NowPlayingHost.IsTransitionReversed = false;
            NowPlayingHost.Content = page;
            RootGrid.Classes.Set(NowPlayingClass, true);
            UpdateWindowTitle();
            page.FocusBackButton();
        }

        void CloseNowPlaying()
        {
            if (NowPlayingHost.Content is not NowPlayingPage page)
                return;

            page.CloseRequested -= CloseNowPlaying;
            NowPlayingHost.IsTransitionReversed = true;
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
