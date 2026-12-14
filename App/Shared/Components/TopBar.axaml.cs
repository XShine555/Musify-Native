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
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components
{
    public partial class TopBar : View<MusifyViewModel>
    {
        // WebApp top bar: 24 px inline padding on desktop, 16 px up to 1024 px.
        const double DesktopEdgeSpacing = 24;

        const double CompactEdgeSpacing = 16;
        // WebApp: 8 px between top bar items on wide desktops, 12 px from 1025 to 1280 px.
        const double NarrowDesktopMaxWidth = 1280;
        const double DesktopItemSpacing = 8;
        const double NarrowDesktopItemSpacing = 12;
        const double BrandTrailingPadding = 10;

        // Keeps the caption buttons' hover surface from touching the account name.
        const double CaptionLeadingSpacing = 16;

        NativeRoute _page = NativeRoute.Home;

        // Set while a profile shows all of its songs, which the web serves as its own created-songs route.
        string? _createdSongsCreatorName;

        CancellationTokenSource? _searchDebounce;

        bool _desktopHeaderIntegrated;

        double _captionInset;

        // The search width is fitted after every layout pass of the window, so the text is only measured again after
        // one of its inputs changed.
        SearchFitInputs _fittedSearch;

        public event Action<NativeRoute>? RouteRequested;

        public event Action? SearchRequested;

        public TopBar()
        {
            InitializeComponent();
            if (AccountButton.Flyout is PopupFlyoutBase accountFlyout)
                MenuExitMotion.Attach(accountFlyout);

            DataContextChanged += OnDataContextChanged;
            TopBarGrid.LayoutUpdated += (_, _) => FitDesktopSearch();

            DetachedFromVisualTree += (_, _) =>
            {
                _searchDebounce?.Cancel();
                _searchDebounce?.Dispose();
                _searchDebounce = null;
            };

            TopBarGrid.Classes.CollectionChanged += (_, _) => ApplyLayout();
            ApplyLayout();
        }

        bool IsCompact => TopBarGrid.Classes.Contains(ViewPortClasses.CompactClass);

        public void SetDesktopHeader(bool integrated, double captionInset)
        {
            _desktopHeaderIntegrated = integrated;
            _captionInset = captionInset;
            ApplyLayout();
        }

        void ApplyLayout()
        {
            var isCompact = IsCompact;
            var integrated = _desktopHeaderIntegrated && !isCompact;

            // The column widths below are reset, so the next layout pass must fit the search again.
            _fittedSearch = default;
            if (isCompact)
            {
                // The compact style owns the spacing again; the desktop width rule sets it on the next fit.
                TopBarGrid.ClearValue(Grid.ColumnSpacingProperty);
                ActionsPanel.ClearValue(StackPanel.SpacingProperty);
                BrandPanel.ClearValue(MarginProperty);
            }

            TopBarGrid.ColumnDefinitions[0].Width = isCompact ? new GridLength(0) : GridLength.Auto;
            TopBarGrid.ColumnDefinitions[1].Width =
                isCompact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            TopBarGrid.ColumnDefinitions[2].Width =
                isCompact ? new GridLength(1, GridUnitType.Star) : new GridLength(350);
            TopBarGrid.ColumnDefinitions[3].Width = GridLength.Auto;
            TopBarGrid.Margin = isCompact
                ? new Thickness(CompactEdgeSpacing, 0)
                : new Thickness(
                    DesktopEdgeSpacing,
                    0,
                    integrated ? _captionInset + CaptionLeadingSpacing : DesktopEdgeSpacing,
                    0);

            WindowDecorationProperties.SetElementRole(
                TopBarGrid,
                integrated ? WindowDecorationsElementRole.TitleBar : WindowDecorationsElementRole.None);
            WindowDecorationProperties.SetElementRole(
                SearchSurface,
                integrated ? WindowDecorationsElementRole.User : WindowDecorationsElementRole.None);
            WindowDecorationProperties.SetElementRole(
                ActionsPanel,
                integrated ? WindowDecorationsElementRole.User : WindowDecorationsElementRole.None);
        }

        void FitDesktopSearch()
        {
            if (IsCompact || TopBarGrid.Bounds.Width <= 0)
                return;

            // The brand keeps the WebApp's 10 px trailing padding whatever the column spacing.
            var itemSpacing = Bounds.Width <= NarrowDesktopMaxWidth ? NarrowDesktopItemSpacing : DesktopItemSpacing;
            if (TopBarGrid.ColumnSpacing != itemSpacing || ActionsPanel.Spacing != itemSpacing)
            {
                TopBarGrid.ColumnSpacing = itemSpacing;
                ActionsPanel.Spacing = itemSpacing;
                BrandPanel.Margin = new Thickness(0, 0, BrandTrailingPadding - itemSpacing, 0);
            }

            var inputs = new SearchFitInputs(
                TopBarGrid.Bounds.Width,
                ActionsPanel.Bounds.Width,
                GreetingHeading.IsVisible,
                string.Concat(GreetingHeading.Children.OfType<TextBlock>().Where(text => text.IsVisible).Select(text => text.Text)),
                SubtitleText.Text ?? string.Empty);
            if (inputs == _fittedSearch)
                return;

            _fittedSearch = inputs;

            var headingWidth = GreetingHeading.IsVisible
                ? GreetingHeading.Children.OfType<TextBlock>().Where(text => text.IsVisible).Sum(MeasureNaturalTextWidth)
                : 0;
            var greetingWidth = Math.Min(
                350,
                Math.Max(headingWidth, SubtitleText.IsVisible ? MeasureNaturalTextWidth(SubtitleText) : 0)
                    + GreetingPanel.Margin.Left);
            var brandWidth = BrandPanel.Bounds.Width + BrandPanel.Margin.Right;
            var available = TopBarGrid.Bounds.Width
                - brandWidth
                - ActionsPanel.Bounds.Width
                - (TopBarGrid.ColumnSpacing * 3);
            var searchWidth = Math.Clamp(available - greetingWidth, 140, 350);

            if (Math.Abs(TopBarGrid.ColumnDefinitions[2].Width.Value - searchWidth) > 0.5)
                TopBarGrid.ColumnDefinitions[2].Width = new GridLength(searchWidth);
        }

        readonly record struct SearchFitInputs(
            double GridWidth,
            double ActionsWidth,
            bool IsHeadingVisible,
            string HeadingText,
            string SubtitleText);

        static double MeasureNaturalTextWidth(TextBlock text) =>
            new FormattedText(
                text.Text ?? string.Empty,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                text.FontSize,
                text.Foreground ?? Brushes.White).WidthIncludingTrailingWhitespace;

        public void SetPage(NativeRoute page)
        {
            _page = page;
            if (page != NativeRoute.UserProfile)
                _createdSongsCreatorName = null;

            UpdateGreeting(ViewModel?.IsSignedIn == true);
        }

        public void ShowCreatedSongs(string creatorName)
        {
            _createdSongsCreatorName = creatorName;
            UpdateGreeting(ViewModel?.IsSignedIn == true);
        }

        public void HideCreatedSongs()
        {
            _createdSongsCreatorName = null;
            UpdateGreeting(ViewModel?.IsSignedIn == true);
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

        void ScheduleSearch()
        {
            BackgroundTasks.Run(_ => ScheduleSearchAsync(), nameof(ScheduleSearch));
        }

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
                ViewModel.PropertyChanged += OnViewModelPropertyChanged;
                ViewModel.Library.PropertyChanged += OnLibraryPropertyChanged;
                UpdateAccountInitials(ViewModel.AccountName);
                UpdateGreeting(ViewModel.IsSignedIn);
                if (ViewModel.IsSignedIn)
                    ViewModel.Notifications.RefreshCountCommand.Execute(null);
            }
        }

        void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (sender is MusifyViewModel viewModel
                && (eventArgs.PropertyName == nameof(MusifyViewModel.AccountName)
                    || eventArgs.PropertyName == nameof(MusifyViewModel.IsSignedIn)))
            {
                UpdateAccountInitials(viewModel.AccountName);
                UpdateGreeting(viewModel.IsSignedIn);
                if (viewModel.IsSignedIn && eventArgs.PropertyName == nameof(MusifyViewModel.IsSignedIn))
                    viewModel.Notifications.RefreshCountCommand.Execute(null);
            }
        }

        void OnLibraryPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (_page == NativeRoute.Collection
                && eventArgs.PropertyName == nameof(ViewModel.Library.SelectedCollection))
                UpdateGreeting(ViewModel?.IsSignedIn == true);
        }

        void UpdateAccountInitials(string accountName)
        {
            var initials = string.Join(string.Empty, accountName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(part => char.ToUpperInvariant(part[0])));
            AccountInitials.Text = initials;
        }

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
