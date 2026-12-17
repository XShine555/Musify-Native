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
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Navigation
{
    public partial class TopBar : View<MusifyViewModel>
    {
        // Keeps the caption buttons' hover surface from touching the account name.
        const double CaptionLeadingSpacing = 16;

        NativeRoute _page = NativeRoute.Home;

        // Set while a profile shows all of its songs, which the web serves as its own created-songs route.
        string? _createdSongsCreatorName;

        CancellationTokenSource? _searchDebounce;

        public event Action<NativeRoute>? RouteRequested;

        public event Action? SearchRequested;

        public TopBar()
        {
            InitializeComponent();
            if (AccountButton.Flyout is PopupFlyoutBase accountFlyout)
                MenuExitMotion.Attach(accountFlyout);

            DataContextChanged += OnDataContextChanged;

            DetachedFromVisualTree += (_, _) =>
            {
                _searchDebounce?.Cancel();
                _searchDebounce?.Dispose();
                _searchDebounce = null;
            };
        }

        // A window that draws its own caption buttons tells the top bar how much room they need on the right.
        public void SetCaptionInset(double captionInset)
        {
            TopBarGrid.Classes.Set("caption-host", true);
            CaptionInsetSpacer.Width = captionInset + CaptionLeadingSpacing;
        }

        public void SetPage(NativeRoute page)
        {
            _page = page;
            if (page != NativeRoute.UserProfile)
                _createdSongsCreatorName = null;

            UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        public void ShowCreatedSongs(string creatorName)
        {
            _createdSongsCreatorName = creatorName;
            UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        public void HideCreatedSongs()
        {
            _createdSongsCreatorName = null;
            UpdateGreeting(ViewModel?.Account.IsSignedIn == true);
        }

        void OnSearchKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Enter)
            {
                return;
            }

            eventArgs.Handled = true;
            ScheduleSearch();
        }

        void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) => ScheduleSearch();

        void ScheduleSearch() => ViewModel?.Background.Run(_ => ScheduleSearchAsync(), nameof(ScheduleSearch));

        async Task ScheduleSearchAsync()
        {
            _searchDebounce?.Cancel();
            _searchDebounce?.Dispose();
            _searchDebounce = null;

            if (string.IsNullOrWhiteSpace(SearchInput.Text))
                return;

            var debounce = new CancellationTokenSource();
            _searchDebounce = debounce;
            try
            {
                await Task.Delay(400, debounce.Token);
                if (!debounce.IsCancellationRequested)
                    SearchRequested?.Invoke();
            }
            catch (OperationCanceledException) when (debounce.IsCancellationRequested)
            {
                // A newer keystroke replaced this debounce.
            }
        }

        void OnNotificationsOpening(object? sender, EventArgs e) =>
            ViewModel?.Notifications.LoadCommand.Execute(null);

        void OnAccountClicked(object? sender, RoutedEventArgs eventArgs) =>
            RouteRequested?.Invoke(NativeRoute.Account);

        void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            if (ViewModel != null)
            {
                ViewModel.Account.PropertyChanged += OnAccountPropertyChanged;
                ViewModel.Library.PropertyChanged += OnLibraryPropertyChanged;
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

        void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (_page == NativeRoute.Collection
                && eventArgs.PropertyName == nameof(ViewModel.Library.SelectedCollection))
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
            if (_page == NativeRoute.UserProfile && _createdSongsCreatorName != null)
                return PageSubtitles.ForCreatedSongs(_createdSongsCreatorName);

            var collection = ViewModel?.Library.SelectedCollection;
            if (_page == NativeRoute.Collection && collection != null)
                return PageSubtitles.ForCollection(collection);

            return PageSubtitles.ForRoute(_page);
        }
    }
}
