using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Shell;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Shared.Components.Navigation
{
    public partial class TopBar : View<MusifyViewModel>
    {
        NativeRoute _page = NativeRoute.Home;

        IPageSubtitle? _pageSubtitle;

        MusifyViewModel? _observedViewModel;

        SearchDebouncer? _searchDebouncer;

        public event Action<NativeRoute>? RouteRequested;

        public event Action? SearchRequested;

        public TopBar()
        {
            InitializeComponent();
            if (AccountButton.Flyout is PopupFlyoutBase accountFlyout)
                MenuExitMotion.Attach(accountFlyout);

            DataContextChanged += OnDataContextChanged;

            DetachedFromVisualTree += (_, _) => _searchDebouncer?.Cancel();
        }

        public void SetCaptionInset(double captionInset)
        {
            TopBarGrid.Classes.Set("caption-host", true);
            CaptionInsetSpacer.Width = captionInset;
        }

        public void SetPage(NativeRoute page)
        {
            _page = page;

            if (page != NativeRoute.Search && ViewModel != null)
                ViewModel.Search.Query = string.Empty;

            UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        public void SetPageSubtitle(IPageSubtitle? pageSubtitle)
        {
            if (_pageSubtitle != null)
                _pageSubtitle.PropertyChanged -= OnPageSubtitleChanged;

            _pageSubtitle = pageSubtitle;

            if (_pageSubtitle != null)
                _pageSubtitle.PropertyChanged += OnPageSubtitleChanged;

            UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        void OnPageSubtitleChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(IPageSubtitle.Subtitle))
                UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        void OnSearchKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Enter)
                return;

            eventArgs.Handled = true;
            ScheduleSearch();
        }

        void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) => ScheduleSearch();

        void ScheduleSearch()
        {
            if (string.IsNullOrWhiteSpace(SearchInput.Text))
                _searchDebouncer?.Cancel();
            else
                _searchDebouncer?.Request();
        }

        void OnNotificationsOpening(object? sender, EventArgs e)
        {
            if (ViewportClasses.IsPhone(this) && e is CancelEventArgs cancel)
            {
                cancel.Cancel = true;
                RouteRequested?.Invoke(NativeRoute.Notifications);
                return;
            }

            ViewModel?.Notifications.LoadCommand.Execute(null);
        }

        void OnAccountFlyoutOpening(object? sender, EventArgs e)
        {
            if (!ViewportClasses.IsPhone(this) || e is not CancelEventArgs cancel || ViewModel == null)
                return;

            cancel.Cancel = true;
            var account = ViewModel.Account;
            OptionSheet.ShowActionList(
                AccountButton,
                account.AccountName,
                [
                    MenuAction.Create(UiText.ViewProfile, IconKind.User, isEnabled: true, () => RouteRequested?.Invoke(NativeRoute.Account)),
                    MenuAction.Create(UiText.LogOut, IconKind.Logout, isEnabled: true, () => account.SignOutCommand.Execute(null))
                ]);
        }

        void OnAdminBackClicked(object? sender, RoutedEventArgs eventArgs) =>
            RouteRequested?.Invoke(NativeRoute.Home);

        void OnAccountClicked(object? sender, RoutedEventArgs eventArgs) =>
            RouteRequested?.Invoke(NativeRoute.Account);

        void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            _searchDebouncer?.Dispose();
            _searchDebouncer = ViewModel?.Debouncers.Create(
                SearchDebouncer.NavigationDelay,
                () => SearchRequested?.Invoke());

            if (_observedViewModel != null)
            {
                _observedViewModel.Account.PropertyChanged -= OnAccountPropertyChanged;
                _observedViewModel.Browser.PropertyChanged -= OnBrowserPropertyChanged;
            }

            _observedViewModel = ViewModel;

            if (ViewModel != null)
            {
                ViewModel.Account.PropertyChanged += OnAccountPropertyChanged;
                ViewModel.Browser.PropertyChanged += OnBrowserPropertyChanged;
                UpdateAccountInitials(ViewModel.Account.AccountName);
                UpdateGreeting(ViewModel.Account.IsSignedIn);
                if (ViewModel.Account.IsSignedIn)
                    ViewModel.Notifications.RefreshCountCommand.Execute(null);
            }
        }

        void OnAccountPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (ViewModel != null
                && (eventArgs.PropertyName == nameof(AccountViewModel.AccountName)
                    || eventArgs.PropertyName == nameof(AccountViewModel.IsSignedIn)))
            {
                UpdateAccountInitials(ViewModel.Account.AccountName);
                UpdateGreeting(ViewModel.Account.IsSignedIn);
                if (ViewModel.Account.IsSignedIn && eventArgs.PropertyName == nameof(AccountViewModel.IsSignedIn))
                    ViewModel.Notifications.RefreshCountCommand.Execute(null);
            }
        }

        void OnBrowserPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (_page == NativeRoute.Collection
                && eventArgs.PropertyName == nameof(ViewModel.Browser.Selected))
                UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        void UpdateAccountInitials(string accountName) => AccountInitials.Text = NameInitials.FromName(accountName);

        void UpdateGreeting(bool isSignedIn)
        {
            var isAdminPage = _page.IsAdministration();
            GreetingPrefix.IsVisible = isSignedIn && !isAdminPage;
            GreetingName.IsVisible = isSignedIn && !isAdminPage;
            GuestGreeting.IsVisible = !isSignedIn && !isAdminPage;
            AdminGreeting.IsVisible = isAdminPage;
            SubtitleText.Text = isAdminPage
                ? UiText.CommunityCatalog
                : isSignedIn ? GetSubtitle() : UiText.SignedOutWelcomeSubtitle;
            SearchSurface.Classes.Set("admin", isAdminPage);
            NotificationButton.Classes.Set("admin", isAdminPage);
            ActionsPanel.Classes.Set("admin", isAdminPage);
            AdminCompactPanel.Classes.Set("admin", isAdminPage);
        }

        string GetSubtitle()
        {
            var pageSubtitle = _pageSubtitle?.Subtitle;
            if (pageSubtitle != null)
                return pageSubtitle;

            var collection = ViewModel?.Browser.Selected;
            if (_page == NativeRoute.Collection && collection != null)
                return PageSubtitles.ForCollection(collection);

            return PageSubtitles.ForRoute(_page);
        }
    }
}
