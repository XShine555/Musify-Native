using System.Collections.ObjectModel;
using Avalonia;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Native.Shared.Components;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class MusicPage : UserControl
{
    private TrackViewModel? _trackPendingDelete;
    private LibraryViewModel? _viewModel;
    private bool _updatingGenreFilter;
    private bool? _wideTableLayout;
    private TrackEditorPage? _pendingInlineEditor;
    private readonly ObservableCollection<TrackViewModel> _displayedTracks = [];

    public TrackEditorPage? InlineEditor => DesktopTracks.GetVisualDescendants().OfType<ContentControl>()
        .Select(control => control.Content)
        .OfType<TrackEditorPage>()
        .FirstOrDefault();

    public MusicPage()
    {
        InitializeComponent();
        DesktopTracks.ItemsSource = _displayedTracks;
        DesktopTracks.LayoutUpdated += (_, _) =>
        {
            UpdateResponsiveLayout();
            if (DesktopMusic.IsVisible && _pendingInlineEditor is { } editor && !ReferenceEquals(InlineEditor, editor))
                MountInlineEditor(editor);
        };
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        DataContextChanged += (_, _) => BindViewModel();
        AttachedToVisualTree += (_, _) => { BindViewModel(); UpdateResponsiveLayout(); };
        DetachedFromVisualTree += (_, _) => { if (_viewModel is not null) _viewModel.MyTracks.CollectionChanged -= OnTracksChanged; _viewModel = null; };
    }

    public bool MountInlineEditor(TrackEditorPage editor)
    {
        _pendingInlineEditor = editor;
        if (_viewModel?.Editor.SelectedTrack is not { } selectedTrack) return false;
        var host = DesktopTracks.GetVisualDescendants().OfType<ContentControl>()
            .FirstOrDefault(control => control.Name == "InlineEditorHost" &&
                control.DataContext is TrackViewModel track && track.Id == selectedTrack.Id);
        var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");
        var summary = row is null ? null : GetActiveSummary(row);
        if (host is null || row is null || summary is null) return false;

        if (editor.Parent is ContentControl previousHost && !ReferenceEquals(previousHost, host)) previousHost.Content = null;
        host.Content = editor;
        host.IsVisible = true;
        summary.IsVisible = false;
        editor.SetInlineDesktopMode(true);
        editor.SetInlineWideMode(MusicWideHeader.IsVisible);
        return true;
    }

    public bool UnmountInlineEditor(TrackEditorPage editor)
    {
        _pendingInlineEditor = null;
        var host = DesktopTracks.GetVisualDescendants().OfType<ContentControl>()
            .FirstOrDefault(control => ReferenceEquals(control.Content, editor));
        var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");
        var summary = row is null ? null : GetActiveSummary(row);
        if (host is null || summary is null) return false;

        host.Content = null;
        host.IsVisible = false;
        summary.IsVisible = true;
        return true;
    }

    private void UpdateResponsiveLayout()
    {
        var compact = (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;
        if (DesktopMusic.IsVisible == compact) DesktopMusic.IsVisible = !compact;
        if (MobileMusic.IsVisible != compact) MobileMusic.IsVisible = compact;
        var wideTable = !compact && DesktopTrackLibrary.Bounds.Width - 48 >= 1100;
        if (_wideTableLayout != wideTable)
        {
            _wideTableLayout = wideTable;
            MusicWideHeader.IsVisible = wideTable;
            var headerHeight = wideTable ? 40 : 0;
            DesktopTracksScroll.Margin = wideTable ? new Avalonia.Thickness(-12, 0, -12, 0) : new Avalonia.Thickness(12, 4, 12, 0);
            if (DesktopTrackLibrary.Child is Grid libraryGrid && libraryGrid.RowDefinitions.Count > 2)
                libraryGrid.RowDefinitions[2].Height = new Avalonia.Controls.GridLength(headerHeight);
        }
        foreach (var row in DesktopTracks.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Name == "MusicTrackRow"))
        {
            var compactSummary = row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackSummary");
            var wideSummary = row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackWideSummary");
            var editing = row.GetVisualDescendants().OfType<ContentControl>()
                .Any(control => control.Name == "InlineEditorHost" && control.IsVisible);
            var inlineEditor = row.GetVisualDescendants().OfType<ContentControl>()
                .FirstOrDefault(control => control.Name == "InlineEditorHost")?.Content as TrackEditorPage;
            inlineEditor?.SetInlineWideMode(wideTable);
            if (compactSummary is not null && compactSummary.IsVisible != (!editing && !wideTable))
                compactSummary.IsVisible = !editing && !wideTable;
            if (wideSummary is not null && wideSummary.IsVisible != (!editing && wideTable))
                wideSummary.IsVisible = !editing && wideTable;
            if (wideSummary is not null && row.DataContext is TrackViewModel track)
            {
                var date = wideSummary.GetVisualDescendants().OfType<TextBlock>()
                    .FirstOrDefault(text => text.Name == "AddedDateText");
                if (date is not null)
                {
                    var formattedDate = FormatAddedDate(track.Track.CreatedAt);
                    if (date.Text != formattedDate) date.Text = formattedDate;
                }
            }
            // Web compact-row: 12 px padding around a 48 px cover (72 px) with an 8 px gap, like the wide rows.
            var rowHeight = 72;
            if (row.MinHeight != rowHeight) row.MinHeight = rowHeight;
            var rowMargin = new Avalonia.Thickness(0, 8, 0, 0);
            if (row.Margin != rowMargin) row.Margin = rowMargin;
        }
        var filterWidth = Math.Max(0, DesktopTrackLibrary.Bounds.Width - 48);
        var selectWidth = Math.Min(200, Math.Max(0, (filterWidth - 232) / 2));
        var selectColumnWidth = new Avalonia.Controls.GridLength(selectWidth);
        if (MusicFilters.ColumnDefinitions[0].Width != selectColumnWidth) MusicFilters.ColumnDefinitions[0].Width = selectColumnWidth;
        if (MusicFilters.ColumnDefinitions[1].Width != selectColumnWidth) MusicFilters.ColumnDefinitions[1].Width = selectColumnWidth;
        var searchWidth = Math.Min(480, Math.Max(0, filterWidth - 2 * selectWidth - 32));
        if (SongFilterSurface.Width != searchWidth) SongFilterSurface.Width = searchWidth;
        var hasTracks = _viewModel?.MyTracks.Count > 0;
        if (DesktopTrackLibrary.IsVisible != hasTracks) DesktopTrackLibrary.IsVisible = hasTracks;
        if (DesktopEmptyArea.IsVisible == hasTracks) DesktopEmptyArea.IsVisible = !hasTracks;
        if (MobileEmptyArea.IsVisible == hasTracks) MobileEmptyArea.IsVisible = !hasTracks;
        if (FloatingUpload.IsVisible != hasTracks) FloatingUpload.IsVisible = hasTracks;
        var heading = hasTracks ? "Uploaded songs" : "Music";
        if (MobileHeading.Text != heading) MobileHeading.Text = heading;
        var subtitle = hasTracks ? "Tap a song to play it, or use the pencil to edit it." : "Manage your songs and their details.";
        if (MobileSubtitle.Text != subtitle) MobileSubtitle.Text = subtitle;
    }

    private void BindViewModel()
    {
        if (_viewModel is not null) _viewModel.MyTracks.CollectionChanged -= OnTracksChanged;
        _viewModel = DataContext as LibraryViewModel;
        if (_viewModel is not null) _viewModel.MyTracks.CollectionChanged += OnTracksChanged;
        MobileTracks.ItemsSource = _viewModel?.MyTracks;
        RefreshTracks();
    }

    private void OnTracksChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs eventArgs) => RefreshTracks();

    private Grid? GetActiveSummary(Grid row)
    {
        var expectedName = MusicWideHeader.IsVisible ? "MusicTrackWideSummary" : "MusicTrackSummary";
        return row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == expectedName);
    }

    private static string FormatAddedDate(DateTime date)
    {
        var utcDate = date.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : date.ToUniversalTime();
        return utcDate.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"));
    }
    private void OnSearchChanged(object? sender, TextChangedEventArgs eventArgs) => RefreshTracks();
    private void OnFilterChanged(object? sender, SelectionChangedEventArgs eventArgs)
    {
        if (!_updatingGenreFilter) RefreshTracks();
    }

    private void RefreshTracks()
    {
        if (DesktopTracks is null || _viewModel is null) return;
        var selectedGenre = (GenreFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        var genres = _viewModel.MyTracks.SelectMany(track => track.Track.Tags).Distinct().Order(StringComparer.Ordinal).ToArray();
        var previousGenres = GenreFilter.ItemsSource as ComboBoxItem[];
        if (previousGenres is null || !previousGenres.Skip(1).Select(item => item.Tag as string).SequenceEqual(genres))
        {
            _updatingGenreFilter = true;
            try
            {
                GenreFilter.ItemsSource = new[] { new ComboBoxItem { Content = "All genres" } }
                    .Concat(genres.Select(value => new ComboBoxItem { Content = GenrePicker.DisplayName(value), Tag = value }))
                    .ToArray();
                GenreFilter.SelectedItem = selectedGenre is null
                    ? GenreFilter.Items.Cast<ComboBoxItem>().First()
                    : GenreFilter.Items.Cast<ComboBoxItem>().FirstOrDefault(item => Equals(item.Tag, selectedGenre))
                        ?? GenreFilter.Items.Cast<ComboBoxItem>().First();
            }
            finally
            {
                _updatingGenreFilter = false;
            }
        }
        var query = SongSearch.Text?.Trim() ?? string.Empty;
        var genre = (GenreFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        var status = (StatusFilter.SelectedItem as ComboBoxItem)?.Content as string;
        var tracks = _viewModel.MyTracks.Where(track => (query.Length == 0 || $"{track.Title} {track.ArtistName}".Contains(query, StringComparison.OrdinalIgnoreCase))
            && (genre is null or "All genres" || track.Track.Tags.Contains(genre))
            && (status is null or "All statuses" || status switch
            {
                "Processed" => string.Equals(track.Track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase),
                "Queued" => string.Equals(track.Track.AudioStatus, "Pending", StringComparison.OrdinalIgnoreCase) || string.Equals(track.Track.AudioStatus, "Queued", StringComparison.OrdinalIgnoreCase),
                "Processing" => string.Equals(track.Track.AudioStatus, "Processing", StringComparison.OrdinalIgnoreCase),
                "Errors" => string.Equals(track.Track.AudioStatus, "Failed", StringComparison.OrdinalIgnoreCase),
                _ => false
            })).ToArray();
        _displayedTracks.Clear();
        foreach (var track in tracks) _displayedTracks.Add(track);
        NoMatchingTracks.IsVisible = _viewModel.MyTracks.Count > 0 && _displayedTracks.Count == 0;
        UpdateResponsiveLayout();
    }

    private void OnDeleteTrackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (DataContext is not LibraryViewModel viewModel || sender is not Button { Tag: TrackViewModel track } || viewModel.IsLoading)
            return;

        _trackPendingDelete = track;
        DeleteConfirmation.Message = $"Delete ‘{track.Title}’ permanently?";
        DeleteConfirmation.IsOpen = true;
    }

    private void OnTrackRowPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
    {
        if (eventArgs.InitialPressMouseButton != MouseButton.Left || IsInteractiveTrackSource(eventArgs.Source) ||
            sender is Grid summary && IsDisabledDeleteTarget(summary, eventArgs.GetPosition(summary))) return;
        if (sender is Grid { DataContext: TrackViewModel track } && track.CanPlay)
            _ = track.PlayCommand.ExecuteAsync();
    }

    private void OnTrackRowKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key is not (Key.Enter or Key.Space) || IsInteractiveTrackSource(eventArgs.Source)) return;
        if (sender is Grid { DataContext: TrackViewModel track } && track.CanPlay)
        {
            eventArgs.Handled = true;
            _ = track.PlayCommand.ExecuteAsync();
        }
    }

    private static bool IsInteractiveTrackSource(object? source)
    {
        if (source is not Control control) return false;
        return control is Button or TextBox or ComboBox || control.GetVisualAncestors()
            .Any(parent => parent is Button or TextBox or ComboBox);
    }

    private static bool IsDisabledDeleteTarget(Grid summary, Point position)
    {
        var delete = summary.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Delete song");
        if (delete is null || !delete.IsVisible) return false;
        var location = delete.TranslatePoint(default, summary);
        return location is { } point && new Rect(point, delete.Bounds.Size).Contains(position);
    }

    private async void OnDeleteConfirmed(object? sender, EventArgs eventArgs)
    {
        if (_trackPendingDelete is not { } track || DataContext is not LibraryViewModel viewModel) return;
        _trackPendingDelete = null;

        await viewModel.DeleteTrackAsync(track.Id);
    }
}
