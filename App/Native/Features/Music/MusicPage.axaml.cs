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
                var editor = _pendingInlineEditor;
                if (DesktopMusic.IsVisible && editor != null && !ReferenceEquals(InlineEditor, editor))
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
            var selectedTrack = (DataContext as MusifyViewModel)?.Library.Editor.SelectedTrack;
            if (selectedTrack == null)
                return false;

            var host = DesktopTracks
                .GetVisualDescendants()
                .OfType<ContentControl>()
                .FirstOrDefault(control =>
                {
                    var track = control.DataContext as TrackViewModel;
                    return control.Name == "InlineEditorHost" && track != null && track.Id == selectedTrack.Id;
                });
            var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");
            var summary = row == null ? null : GetActiveSummary(row);

            if (host == null || row == null || summary == null)
                return false;

            var previousHost = editor.Parent as ContentControl;
            if (previousHost != null && !ReferenceEquals(previousHost, host))
                previousHost.Content = null;
            host.Content = editor;
            host.IsVisible = true;
            summary.IsVisible = false;
            editor.SetInlineDesktopMode(isInline: true);
            editor.SetInlineWideMode(MusicWideHeader.IsVisible);
            return true;
        }

        public bool UnmountInlineEditor(TrackEditorPage editor)
        {
            _pendingInlineEditor = null;
            var host = DesktopTracks.GetVisualDescendants().OfType<ContentControl>()
                .FirstOrDefault(control => ReferenceEquals(control.Content, editor));
            var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");
            var summary = row == null ? null : GetActiveSummary(row);

            if (host == null || summary == null)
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
                var libraryGrid = DesktopTrackLibrary.Child as Grid;
                if (libraryGrid != null && libraryGrid.RowDefinitions.Count > 2)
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
                if (compactSummary != null && compactSummary.IsVisible != (!editing && !wideTable))
                    compactSummary.IsVisible = !editing && !wideTable;
                if (wideSummary != null && wideSummary.IsVisible != (!editing && wideTable))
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

            if (_music == null)
                return;

            _music.PropertyChanged += OnMusicPropertyChanged;
            SyncFilterControls();
        }

        void UnbindViewModel()
        {
            if (_music != null)
                _music.PropertyChanged -= OnMusicPropertyChanged;
            _music = null;
        }

        void OnMusicPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => SyncFilterControls();

        /// <summary>Mirrors the view model's genre and status choices into the two filter combo boxes.</summary>
        void SyncFilterControls()
        {
            if (_music == null)
                return;

            _updatingFilters = true;
            try
            {
                var genres = _music.GenreOptions;
                var current = GenreFilter.ItemsSource as ComboBoxItem[];
                if (current == null || !current.Select(item => item.Tag as string).SequenceEqual(genres))
                {
                    GenreFilter.ItemsSource = genres
                        .Select(genre => new ComboBoxItem
                        {
                            Content = genre == null ? "All genres" : GenrePicker.DisplayName(genre),
                            Tag = genre
                        })
                        .ToArray();
                }

                var genreItem = GenreFilter.Items
                    .Cast<ComboBoxItem>()
                    .FirstOrDefault(item => Equals(item.Tag, _music.SelectedGenre));
                if (genreItem != null && !ReferenceEquals(GenreFilter.SelectedItem, genreItem))
                    GenreFilter.SelectedItem = genreItem;

                var statusItem = StatusFilter.Items
                    .Cast<ComboBoxItem>()
                    .FirstOrDefault(item => Equals(item.Tag, _music.SelectedStatus));
                if (statusItem != null && !ReferenceEquals(StatusFilter.SelectedItem, statusItem))
                    StatusFilter.SelectedItem = statusItem;
            }
            finally
            {
                _updatingFilters = false;
            }
        }

        void OnGenreChanged(object? sender, SelectionChangedEventArgs eventArgs)
        {
            if (!_updatingFilters && _music != null)
                _music.SelectedGenre = (GenreFilter.SelectedItem as ComboBoxItem)?.Tag as string;
        }

        void OnStatusChanged(object? sender, SelectionChangedEventArgs eventArgs)
        {
            if (_updatingFilters || _music == null)
                return;

            var status = (StatusFilter.SelectedItem as ComboBoxItem)?.Tag as MusicStatusFilter?;
            _music.SelectedStatus = status ?? MusicStatusFilter.All;
        }

        Grid? GetActiveSummary(Grid row)
        {
            var expectedName = MusicWideHeader.IsVisible ? "MusicTrackWideSummary" : "MusicTrackSummary";
            return row.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Name == expectedName);
        }

        void OnDeleteTrackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            var track = (sender as Button)?.Tag as TrackViewModel;
            if (track != null)
                _music?.RequestDelete(track);
        }

        void OnTrackRowPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            var summary = sender as Grid;
            if (eventArgs.InitialPressMouseButton != MouseButton.Left
                || IsInteractiveTrackSource(eventArgs.Source)
                || (summary != null && IsDisabledDeleteTarget(summary, eventArgs.GetPosition(summary))))
                return;

            var track = (sender as Grid)?.DataContext as TrackViewModel;
            if (track != null && track.CanPlay)
                _ = track.PlayCommand.ExecuteAsync();
        }

        void OnTrackRowKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if ((eventArgs.Key != Key.Enter && eventArgs.Key != Key.Space) || IsInteractiveTrackSource(eventArgs.Source))
                return;

            var track = (sender as Grid)?.DataContext as TrackViewModel;
            if (track != null && track.CanPlay)
            {
                eventArgs.Handled = true;
                _ = track.PlayCommand.ExecuteAsync();
            }
        }

        static bool IsInteractiveTrackSource(object? source)
        {
            var control = source as Control;
            if (control == null)
                return false;

            return IsEditableControl(control)
                || control.GetVisualAncestors().Any(parent => IsEditableControl(parent));
        }

        static bool IsEditableControl(Visual visual) =>
            (visual as Button) != null || (visual as TextBox) != null || (visual as ComboBox) != null;

        static bool IsDisabledDeleteTarget(Grid summary, Point position)
        {
            var delete = summary.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Delete song");

            if (delete == null || !delete.IsVisible)
                return false;

            var location = delete.TranslatePoint(default, summary);
            return location != null && new Rect(location.Value, delete.Bounds.Size).Contains(position);
        }

        void OnDeleteConfirmed(object? sender, EventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnDeleteConfirmed), ConfirmDeleteAsync);
        }

        async Task ConfirmDeleteAsync()
        {
            if (_music != null)
                await _music.ConfirmDeleteAsync();
        }
    }
}
