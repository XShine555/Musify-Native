using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Native.Core.Features.Music;
using Native.Core.Shared;
using Native.Core.ViewModels;
using Native.Features.Editors;
using Native.Shared.Components;

namespace Native.Features.Music
{
    public partial class MusicPage : UserControl
    {
        MusicLibraryViewModel? _music;

        TrackEditorPage? _pendingInlineEditor;

        bool _updatingFilters;

        bool? _wideTableLayout;

        public TrackEditorPage? InlineEditor => DesktopTracks
            .GetVisualDescendants()
            .OfType<ContentControl>()
            .Select(control => control.Content)
            .OfType<TrackEditorPage>()
            .FirstOrDefault();

        public MusicPage()
        {
            InitializeComponent();

            DesktopTracks.LayoutUpdated += (_, _) =>
            {
                UpdateResponsiveLayout();
                if (DesktopMusic.IsVisible && _pendingInlineEditor is { } editor && !ReferenceEquals(InlineEditor, editor))
                    MountInlineEditor(editor);
            };

            SizeChanged += (_, _) => UpdateResponsiveLayout();
            DataContextChanged += (_, _) => BindViewModel();

            AttachedToVisualTree += (_, _) =>
            {
                BindViewModel();
                _music?.ResetFilters();
                UpdateResponsiveLayout();
            };

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        public bool MountInlineEditor(TrackEditorPage editor)
        {
            _pendingInlineEditor = editor;
            if (DataContext is not MusifyViewModel { Library.Editor.SelectedTrack: { } selectedTrack })
                return false;

            var host = DesktopTracks
                .GetVisualDescendants()
                .OfType<ContentControl>()
                .FirstOrDefault(control => control.Name == "InlineEditorHost"
                    && control.DataContext is TrackViewModel track
                    && track.Id == selectedTrack.Id);
            var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");
            var summary = row is null ? null : GetActiveSummary(row);

            if (host is null || row is null || summary is null)
                return false;

            if (editor.Parent is ContentControl previousHost && !ReferenceEquals(previousHost, host))
                previousHost.Content = null;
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

            if (host is null || summary is null)
                return false;

            host.Content = null;
            host.IsVisible = false;
            summary.IsVisible = true;
            return true;
        }

        void UpdateResponsiveLayout()
        {
            var compact =
                (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;

            if (DesktopMusic.IsVisible == compact)
                DesktopMusic.IsVisible = !compact;
            if (MobileMusic.IsVisible != compact)
                MobileMusic.IsVisible = compact;

            var wideTable = !compact && DesktopTrackLibrary.Bounds.Width - 48 >= 1100;
            if (_wideTableLayout != wideTable)
            {
                _wideTableLayout = wideTable;
                MusicWideHeader.IsVisible = wideTable;
                var headerHeight = wideTable ? 40 : 0;
                DesktopTracksScroll.Margin = wideTable
                    ? new Avalonia.Thickness(-12, 0, -12, 0)
                    : new Avalonia.Thickness(12, 4, 12, 0);
                if (DesktopTrackLibrary.Child is Grid libraryGrid && libraryGrid.RowDefinitions.Count > 2)
                    libraryGrid.RowDefinitions[2].Height = new Avalonia.Controls.GridLength(headerHeight);
            }

            foreach (var row in DesktopTracks
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Name == "MusicTrackRow"))
            {
                var compactSummary = row.GetVisualDescendants()
                    .OfType<Grid>()
                    .FirstOrDefault(grid => grid.Name == "MusicTrackSummary");
                var wideSummary = row.GetVisualDescendants()
                    .OfType<Grid>()
                    .FirstOrDefault(grid => grid.Name == "MusicTrackWideSummary");
                var editing = row.GetVisualDescendants().OfType<ContentControl>()
                    .Any(control => control.Name == "InlineEditorHost" && control.IsVisible);
                var inlineEditor = row.GetVisualDescendants().OfType<ContentControl>()
                    .FirstOrDefault(control => control.Name == "InlineEditorHost")?.Content as TrackEditorPage;

                inlineEditor?.SetInlineWideMode(wideTable);
                if (compactSummary is not null && compactSummary.IsVisible != (!editing && !wideTable))
                    compactSummary.IsVisible = !editing && !wideTable;
                if (wideSummary is not null && wideSummary.IsVisible != (!editing && wideTable))
                    wideSummary.IsVisible = !editing && wideTable;

                // Web compact-row: 12 px padding around a 48 px cover (72 px) with an 8 px gap, like the wide rows.
                var rowHeight = 72;
                if (row.MinHeight != rowHeight)
                    row.MinHeight = rowHeight;
                var rowMargin = new Avalonia.Thickness(0, 8, 0, 0);
                if (row.Margin != rowMargin)
                    row.Margin = rowMargin;
            }

            var filterWidth = Math.Max(0, DesktopTrackLibrary.Bounds.Width - 48);
            var selectWidth = Math.Min(200, Math.Max(0, (filterWidth - 232) / 2));
            var selectColumnWidth = new Avalonia.Controls.GridLength(selectWidth);
            if (MusicFilters.ColumnDefinitions[0].Width != selectColumnWidth)
                MusicFilters.ColumnDefinitions[0].Width = selectColumnWidth;
            if (MusicFilters.ColumnDefinitions[1].Width != selectColumnWidth)
                MusicFilters.ColumnDefinitions[1].Width = selectColumnWidth;

            var searchWidth = Math.Min(480, Math.Max(0, filterWidth - 2 * selectWidth - 32));
            if (SongFilterSurface.Width != searchWidth)
                SongFilterSurface.Width = searchWidth;
        }

        void BindViewModel()
        {
            UnbindViewModel();
            _music = (DataContext as MusifyViewModel)?.Music;

            if (_music is null)
                return;

            _music.PropertyChanged += OnMusicPropertyChanged;
            SyncFilterControls();
        }

        void UnbindViewModel()
        {
            if (_music is not null)
                _music.PropertyChanged -= OnMusicPropertyChanged;
            _music = null;
        }

        void OnMusicPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => SyncFilterControls();

        /// <summary>Mirrors the view model's genre and status choices into the two filter combo boxes.</summary>
        void SyncFilterControls()
        {
            if (_music is null)
                return;

            _updatingFilters = true;
            try
            {
                var genres = _music.GenreOptions;
                if (GenreFilter.ItemsSource is not ComboBoxItem[] current
                    || !current.Select(item => item.Tag as string).SequenceEqual(genres))
                {
                    GenreFilter.ItemsSource = genres
                        .Select(genre => new ComboBoxItem
                        {
                            Content = genre is null ? "All genres" : GenrePicker.DisplayName(genre),
                            Tag = genre
                        })
                        .ToArray();
                }

                var genreItem = GenreFilter.Items
                    .Cast<ComboBoxItem>()
                    .FirstOrDefault(item => Equals(item.Tag, _music.SelectedGenre));
                if (genreItem is not null && !ReferenceEquals(GenreFilter.SelectedItem, genreItem))
                    GenreFilter.SelectedItem = genreItem;

                var statusItem = StatusFilter.Items
                    .Cast<ComboBoxItem>()
                    .FirstOrDefault(item => Equals(item.Tag, _music.SelectedStatus));
                if (statusItem is not null && !ReferenceEquals(StatusFilter.SelectedItem, statusItem))
                    StatusFilter.SelectedItem = statusItem;
            }
            finally
            {
                _updatingFilters = false;
            }
        }

        void OnGenreChanged(object? sender, SelectionChangedEventArgs eventArgs)
        {
            if (!_updatingFilters && _music is not null)
                _music.SelectedGenre = (GenreFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        }

        void OnStatusChanged(object? sender, SelectionChangedEventArgs eventArgs)
        {
            if (!_updatingFilters && _music is not null)
                _music.SelectedStatus = (StatusFilter.SelectedItem as ComboBoxItem)?.Tag is MusicStatusFilter status
                    ? status
                    : MusicStatusFilter.All;
        }

        Grid? GetActiveSummary(Grid row)
        {
            var expectedName = MusicWideHeader.IsVisible ? "MusicTrackWideSummary" : "MusicTrackSummary";
            return row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == expectedName);
        }

        void OnDeleteTrackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            if (sender is Button { Tag: TrackViewModel track })
                _music?.RequestDelete(track);
        }

        void OnTrackRowPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (eventArgs.InitialPressMouseButton != MouseButton.Left
                || IsInteractiveTrackSource(eventArgs.Source)
                || sender is Grid summary && IsDisabledDeleteTarget(summary, eventArgs.GetPosition(summary)))
                return;

            if (sender is Grid { DataContext: TrackViewModel track } && track.CanPlay)
                _ = track.PlayCommand.ExecuteAsync();
        }

        void OnTrackRowKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key is not (Key.Enter or Key.Space) || IsInteractiveTrackSource(eventArgs.Source))
                return;

            if (sender is Grid { DataContext: TrackViewModel track } && track.CanPlay)
            {
                eventArgs.Handled = true;
                _ = track.PlayCommand.ExecuteAsync();
            }
        }

        static bool IsInteractiveTrackSource(object? source)
        {
            if (source is not Control control)
                return false;

            return control is Button or TextBox or ComboBox || control.GetVisualAncestors()
                .Any(parent => parent is Button or TextBox or ComboBox);
        }

        static bool IsDisabledDeleteTarget(Grid summary, Point position)
        {
            var delete = summary.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Delete song");

            if (delete is null || !delete.IsVisible)
                return false;

            var location = delete.TranslatePoint(default, summary);
            return location is { } point && new Rect(point, delete.Bounds.Size).Contains(position);
        }

        void OnDeleteConfirmed(object? sender, EventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnDeleteConfirmed), ConfirmDeleteAsync);
        }

        async Task ConfirmDeleteAsync()
        {
            if (_music is not null)
                await _music.ConfirmDeleteAsync();
        }
    }
}
