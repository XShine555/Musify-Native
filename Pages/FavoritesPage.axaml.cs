using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class FavoritesPage : UserControl
{
    private LibraryViewModel? _viewModel;
    public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

    public FavoritesPage()
    {
        InitializeComponent();
        DesktopTracks.ItemsSource = DisplayedTracks;
        MobileTracks.ItemsSource = DisplayedTracks;
        DesktopSearch.TextChanged += OnSearchTextChanged;
        MobileSearch.TextChanged += OnSearchTextChanged;
        DataContextChanged += (_, _) => BindViewModel();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
        AttachedToVisualTree += (_, _) =>
        {
            BindViewModel();
            UpdateResponsiveLayout(Bounds.Width);
        };
        DetachedFromVisualTree += (_, _) => UnbindViewModel();
    }

    private void BindViewModel()
    {
        UnbindViewModel();
        _viewModel = (DataContext as MusifyViewModel)?.Library;
        if (_viewModel is null) return;
        _viewModel.FavoriteTracks.CollectionChanged += OnFavoritesChanged;
        RefreshDisplayedTracks();
    }

    private void UnbindViewModel()
    {
        if (_viewModel is not null)
            _viewModel.FavoriteTracks.CollectionChanged -= OnFavoritesChanged;
        _viewModel = null;
    }

    private void OnFavoritesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs eventArgs) => RefreshDisplayedTracks();

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) => RefreshDisplayedTracks();

    private void RefreshDisplayedTracks()
    {
        if (_viewModel is null) return;
        var query = ((MobileFavorites.IsVisible ? MobileSearch.Text : DesktopSearch.Text) ?? string.Empty).Trim();
        var tracks = _viewModel.FavoriteTracks.Where(track =>
            string.IsNullOrEmpty(query) ||
            ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase));
        DisplayedTracks.Clear();
        foreach (var track in tracks) { track.RowNumber = DisplayedTracks.Count + 1; DisplayedTracks.Add(track); }
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        DesktopFavorites.IsVisible = !isCompact;
        MobileFavorites.IsVisible = isCompact;
    }
}
