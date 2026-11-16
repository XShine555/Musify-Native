using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Controls.Chrome;
using Avalonia.Media;
using System.Globalization;
using Native.Core.ViewModels;
using Native.Core.Services;

namespace Native.Shared.Components;

public partial class TopBar : UserControl
{
    private NativeRoute _page = NativeRoute.Home;
    private CancellationTokenSource? _searchDebounce;
    private bool _desktopHeaderIntegrated;
    private double _captionInset;
    private bool _isResponsive;
    public event Action<NativeRoute>? RouteRequested;
    public event Action? SearchRequested;

    public TopBar()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        TopBarGrid.LayoutUpdated += (_, _) => FitDesktopSearch();
        DetachedFromVisualTree += (_, _) => { _searchDebounce?.Cancel(); _searchDebounce?.Dispose(); _searchDebounce = null; };
    }

    public void SetResponsiveMode(bool isResponsive)
    {
        _isResponsive = isResponsive;
        var integrated = _desktopHeaderIntegrated && !isResponsive;
        var isSignedIn = (DataContext as MusifyViewModel)?.IsSignedIn == true;
        BrandPanel.IsVisible = !isResponsive;
        GreetingPanel.IsVisible = !isResponsive;
        NotificationButton.IsVisible = !isResponsive && isSignedIn;
        AccountButton.IsVisible = !isResponsive && isSignedIn;
        GuestAccountButton.IsVisible = !isResponsive && !isSignedIn;
        TopBarGrid.ColumnDefinitions[0].Width = isResponsive
            ? new GridLength(0)
            : new GridLength(160);
        TopBarGrid.ColumnDefinitions[1].Width = isResponsive
            ? new GridLength(0)
            : new GridLength(1, GridUnitType.Star);
        TopBarGrid.ColumnDefinitions[2].Width = isResponsive
            ? new GridLength(1, GridUnitType.Star)
            : new GridLength(350);
        TopBarGrid.ColumnDefinitions[3].Width = isResponsive
            ? new GridLength(0)
            : GridLength.Auto;
        TopBarGrid.ColumnSpacing = isResponsive ? 0 : 16;
        TopBarGrid.Height = isResponsive ? 72 : 94;
        TopBarGrid.Margin = isResponsive ? new Thickness(24, 0) : new Thickness(0, 0, 40 + (integrated ? _captionInset : 0), 0);
        BrandPanel.Margin = new Thickness(36, 0, 0, 0);
        Grid.SetColumn(SearchSurface, 2);
        SearchSurface.MaxWidth = double.PositiveInfinity;
        SearchSurface.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        AccountNameText.IsVisible = true;
        WindowDecorationProperties.SetElementRole(TopBarGrid, integrated ? WindowDecorationsElementRole.TitleBar : WindowDecorationsElementRole.None);
        WindowDecorationProperties.SetElementRole(SearchSurface, integrated ? WindowDecorationsElementRole.User : WindowDecorationsElementRole.None);
        WindowDecorationProperties.SetElementRole(ActionsPanel, integrated ? WindowDecorationsElementRole.User : WindowDecorationsElementRole.None);
    }

    public void SetDesktopHeader(bool integrated, double captionInset)
    {
        _desktopHeaderIntegrated = integrated;
        _captionInset = captionInset;
        SetResponsiveMode(_isResponsive);
    }

    private void FitDesktopSearch()
    {
        if (_isResponsive || TopBarGrid.Bounds.Width <= 0) return;
        var headingWidth = GreetingHeading.IsVisible
            ? GreetingHeading.Children.OfType<TextBlock>().Sum(MeasureNaturalTextWidth)
            : 0;
        var greetingWidth = Math.Min(350, Math.Max(headingWidth, MeasureNaturalTextWidth(SubtitleText)) + GreetingPanel.Margin.Left);
        var available = TopBarGrid.Bounds.Width - 160 - ActionsPanel.Bounds.Width - TopBarGrid.ColumnSpacing * 3;
        var searchWidth = Math.Clamp(available - greetingWidth, 140, 350);
        if (Math.Abs(TopBarGrid.ColumnDefinitions[2].Width.Value - searchWidth) > 0.5)
            TopBarGrid.ColumnDefinitions[2].Width = new GridLength(searchWidth);
    }

    private static double MeasureNaturalTextWidth(TextBlock text) => new FormattedText(text.Text ?? string.Empty,
        CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize,
        text.Foreground ?? Brushes.White).WidthIncludingTrailingWhitespace;

    public void SetPage(NativeRoute page)
    {
        _page = page;
        SubtitleText.Text = GetSubtitle(page, (DataContext as MusifyViewModel)?.IsSignedIn == true);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key != Key.Enter)
        {
            return;
        }

        eventArgs.Handled = true;
        ScheduleSearch();
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) => ScheduleSearch();

    private async void ScheduleSearch()
    {
        _searchDebounce?.Cancel();
        _searchDebounce?.Dispose();
        _searchDebounce = null;
        if (string.IsNullOrWhiteSpace(SearchInput.Text)) return;
        var debounce = new CancellationTokenSource();
        _searchDebounce = debounce;
        try
        {
            await Task.Delay(400, debounce.Token);
            if (!debounce.IsCancellationRequested) SearchRequested?.Invoke();
        }
        catch (OperationCanceledException) when (debounce.IsCancellationRequested) { }
    }

    private void OnAccountClicked(object? sender, RoutedEventArgs eventArgs) => RouteRequested?.Invoke(NativeRoute.Account);

    private void OnDataContextChanged(object? sender, EventArgs eventArgs)
    {
        if (DataContext is MusifyViewModel viewModel)
        {
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateAccountInitials(viewModel.AccountName);
            UpdateAccountActions(viewModel.IsSignedIn);
            UpdateGreeting(viewModel.IsSignedIn);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
    {
        if (sender is MusifyViewModel viewModel && eventArgs.PropertyName is nameof(MusifyViewModel.AccountName) or nameof(MusifyViewModel.IsSignedIn))
        {
            UpdateAccountInitials(viewModel.AccountName);
            UpdateAccountActions(viewModel.IsSignedIn);
            UpdateGreeting(viewModel.IsSignedIn);
        }
    }

    private void UpdateAccountInitials(string accountName)
    {
        var initials = string.Join(string.Empty, accountName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(part => char.ToUpperInvariant(part[0])));
        AccountInitials.Text = initials;
    }

    private void UpdateAccountActions(bool isSignedIn)
    {
        var isResponsive = _isResponsive;
        NotificationButton.IsVisible = isSignedIn && !isResponsive;
        AccountButton.IsVisible = isSignedIn && !isResponsive;
        GuestAccountButton.IsVisible = !isSignedIn && !isResponsive;
    }

    private void UpdateGreeting(bool isSignedIn)
    {
        GreetingHeading.IsVisible = isSignedIn;
        HeadingPlaceholder.IsVisible = !isSignedIn;
        SubtitleText.Text = GetSubtitle(_page, isSignedIn);
    }

    private static string GetSubtitle(NativeRoute page, bool isSignedIn) => page switch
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
