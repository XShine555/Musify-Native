using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Native.Core.Services.Navigation;
using Native.Core.Shared;
using Native.Core.ViewModels;
using Native.Shared.Behaviors;

namespace Native.Shared.Components
{
    public partial class TopBar : UserControl
    {
        NativeRoute _page = NativeRoute.Home;

        CancellationTokenSource? _searchDebounce;

        bool _desktopHeaderIntegrated;

        double _captionInset;

        public event Action<NativeRoute>? RouteRequested;

        public event Action? SearchRequested;

        public TopBar()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            TopBarGrid.LayoutUpdated += (_, _) => FitDesktopSearch();

            DetachedFromVisualTree += (_, _) =>
            {
                _searchDebounce?.Cancel();
                _searchDebounce?.Dispose();
                _searchDebounce = null;
            };

            // The layout mode arrives as the viewport-compact class; re-apply the grid definitions and window roles when it changes.
            TopBarGrid.Classes.CollectionChanged += (_, _) => ApplyLayout();
            ApplyLayout();
        }

        bool IsCompact => TopBarGrid.Classes.Contains(ViewportClasses.CompactClass);

        public void SetDesktopHeader(bool integrated, double captionInset)
        {
            _desktopHeaderIntegrated = integrated;
            _captionInset = captionInset;
            ApplyLayout();
        }

        /// <summary>
        /// Applies what styles cannot express: grid column widths (ColumnDefinition sizes are not styleable), the right
        /// margin that depends on the runtime window caption inset, and the window decoration roles for an integrated header.
        /// </summary>
        void ApplyLayout()
        {
            var isCompact = IsCompact;
            var integrated = _desktopHeaderIntegrated && !isCompact;
            TopBarGrid.ColumnDefinitions[0].Width = isCompact ? new GridLength(0) : new GridLength(160);
            TopBarGrid.ColumnDefinitions[1].Width =
                isCompact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            TopBarGrid.ColumnDefinitions[2].Width =
                isCompact ? new GridLength(1, GridUnitType.Star) : new GridLength(350);
            TopBarGrid.ColumnDefinitions[3].Width = isCompact ? new GridLength(0) : GridLength.Auto;
            TopBarGrid.Margin = isCompact
                ? new Thickness(24, 0)
                : new Thickness(0, 0, 40 + (integrated ? _captionInset : 0), 0);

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
            // Sizes the search field from the measured greeting and actions width. This is a measured-content rule
            // that no breakpoint style can express, so it stays in code and is skipped in the compact layout.
            if (IsCompact || TopBarGrid.Bounds.Width <= 0)
                return;

            var headingWidth = GreetingHeading.IsVisible
                ? GreetingHeading.Children.OfType<TextBlock>().Sum(MeasureNaturalTextWidth)
                : 0;
            var greetingWidth = Math.Min(
                350,
                Math.Max(headingWidth, MeasureNaturalTextWidth(SubtitleText)) + GreetingPanel.Margin.Left);
            var available = TopBarGrid.Bounds.Width - 160 - ActionsPanel.Bounds.Width - TopBarGrid.ColumnSpacing * 3;
            var searchWidth = Math.Clamp(available - greetingWidth, 140, 350);

            if (Math.Abs(TopBarGrid.ColumnDefinitions[2].Width.Value - searchWidth) > 0.5)
                TopBarGrid.ColumnDefinitions[2].Width = new GridLength(searchWidth);
        }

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
            SubtitleText.Text = GetSubtitle(page, (DataContext as MusifyViewModel)?.IsSignedIn == true);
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
            EventTask.RunTraced(nameof(ScheduleSearch), ScheduleSearchAsync);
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

        void OnAccountClicked(object? sender, RoutedEventArgs eventArgs) =>
            RouteRequested?.Invoke(NativeRoute.Account);

        void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            var viewModel = DataContext as MusifyViewModel;
            if (viewModel != null)
            {
                viewModel.PropertyChanged += OnViewModelPropertyChanged;
                UpdateAccountInitials(viewModel.AccountName);
                UpdateGreeting(viewModel.IsSignedIn);
            }
        }

        void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            var viewModel = sender as MusifyViewModel;
            if (viewModel != null
                && (eventArgs.PropertyName == nameof(MusifyViewModel.AccountName)
                    || eventArgs.PropertyName == nameof(MusifyViewModel.IsSignedIn)))
            {
                UpdateAccountInitials(viewModel.AccountName);
                UpdateGreeting(viewModel.IsSignedIn);
            }
        }

        void UpdateAccountInitials(string accountName)
        {
            var initials = string.Join(string.Empty, accountName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(part => char.ToUpperInvariant(part[0])));
            AccountInitials.Text = initials;
        }

        void UpdateGreeting(bool isSignedIn)
        {
            GreetingHeading.IsVisible = isSignedIn;
            HeadingPlaceholder.IsVisible = !isSignedIn;
            SubtitleText.Text = GetSubtitle(_page, isSignedIn);
        }

        static string GetSubtitle(NativeRoute page, bool isSignedIn) => page switch
        {
            NativeRoute.Home when !isSignedIn => "Explora música nueva y encuentra tus próximos favoritos.",
            NativeRoute.Home => "Your soundtrack starts here.",
            NativeRoute.Explore => "Explore new sounds and find your next favorite song.",
            NativeRoute.Search => "Find songs, albums, playlists and users.",
            NativeRoute.Favorites => "Your favorite songs, always close at hand.",
            NativeRoute.Albums => "All your albums in one place.",
            NativeRoute.AlbumEditor => "Shape your new album.",
            NativeRoute.Library => "Your playlists, organized in one place.",
            NativeRoute.Music => "Organize your songs and keep your music close at hand.",
            NativeRoute.Upload => "Review your files before continuing.",
            NativeRoute.UserProfile => "Discover their playlists, favorites and original music.",
            NativeRoute.Collection => "Enjoy the songs in this playlist.",
            _ => "Your soundtrack starts here."
        };
    }
}
