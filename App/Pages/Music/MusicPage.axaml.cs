using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.ViewModels;
using Musify.Native.Pages.Editors;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Music
{
    public partial class MusicPage : View<MusifyViewModel>
    {
        MusicLibraryViewModel? _music;

        TrackEditorPage? _pendingInlineEditor;

        bool _updatingFilters;

        const string WideTableClass = "music-table-wide";

        bool IsWideTable => DesktopTrackLibrary.Classes.Contains(WideTableClass);

        public TrackEditorPage? InlineEditor => DesktopTracks
            .GetVisualDescendants()
            .OfType<ContentControl>()
            .Select(control => control.Content)
            .OfType<TrackEditorPage>()
            .FirstOrDefault();

        public MusicPage()
        {
            InitializeComponent();

            DesktopTrackLibrary.Classes.CollectionChanged += (_, _) => InlineEditor?.SetInlineWideMode(IsWideTable);

            DesktopTracks.LayoutUpdated += (_, _) =>
            {
                var editor = _pendingInlineEditor;
                if (DesktopMusic.IsVisible && editor != null && !ReferenceEquals(InlineEditor, editor))
                    MountInlineEditor(editor);
            };

            DataContextChanged += (_, _) => BindViewModel();

            AttachedToVisualTree += (_, _) =>
            {
                BindViewModel();
                _music?.ResetFilters();
            };

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        public bool MountInlineEditor(TrackEditorPage editor)
        {
            _pendingInlineEditor = editor;
            var selectedTrack = ViewModel?.Library.Editor.SelectedTrack;
            if (selectedTrack == null)
                return false;

            var host = DesktopTracks
                .GetVisualDescendants()
                .OfType<ContentControl>()
                .FirstOrDefault(control =>
                {
                    return control.Name == "InlineEditorHost"
                        && control.DataContext is TrackViewModel track
                        && track.Id == selectedTrack.Id;
                });
            var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");

            if (host == null || row == null)
                return false;

            if (editor.Parent is ContentControl previousHost && !ReferenceEquals(previousHost, host))
                previousHost.Content = null;
            host.Content = editor;
            host.IsVisible = true;
            row.Classes.Set("editing", true);
            editor.SetInlineDesktopMode(isInline: true);
            editor.SetInlineWideMode(IsWideTable);
            return true;
        }

        public bool UnmountInlineEditor(TrackEditorPage editor)
        {
            _pendingInlineEditor = null;
            var host = DesktopTracks.GetVisualDescendants().OfType<ContentControl>()
                .FirstOrDefault(control => ReferenceEquals(control.Content, editor));
            var row = host?.GetVisualAncestors().OfType<Grid>().FirstOrDefault(grid => grid.Name == "MusicTrackRow");

            if (host == null || row == null)
                return false;

            host.Content = null;
            host.IsVisible = false;
            row.Classes.Set("editing", false);
            return true;
        }

        void BindViewModel()
        {
            UnbindViewModel();
            _music = ViewModel?.Music;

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

        void SyncFilterControls()
        {
            if (_music == null)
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
                            Content = genre == null ? UiText.AllGenres : GenrePicker.DisplayName(genre),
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
            if (_updatingFilters || _music == null)
                return;

            string? genre = null;
            if (GenreFilter.SelectedItem is ComboBoxItem item && item.Tag is string selectedGenre)
                genre = selectedGenre;

            _music.SelectedGenre = genre;
        }

        void OnStatusChanged(object? sender, SelectionChangedEventArgs eventArgs)
        {
            if (_updatingFilters || _music == null)
                return;

            var status = MusicStatusFilter.All;
            if (StatusFilter.SelectedItem is ComboBoxItem item && item.Tag is MusicStatusFilter selectedStatus)
                status = selectedStatus;

            _music.SelectedStatus = status;
        }

        void OnTrackRowPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (eventArgs.InitialPressMouseButton != MouseButton.Left
                || IsInteractiveTrackSource(eventArgs.Source)
                || (sender is Grid summary && IsDisabledDeleteTarget(summary, eventArgs.GetPosition(summary))))
                return;

            if (sender is Grid senderGrid && senderGrid.DataContext is TrackViewModel track && track.CanPlay)
                track.PlayCommand.Execute(null);
        }

        void OnTrackRowKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if ((eventArgs.Key != Key.Enter && eventArgs.Key != Key.Space) || IsInteractiveTrackSource(eventArgs.Source))
                return;

            if (sender is Grid senderGrid && senderGrid.DataContext is TrackViewModel track && track.CanPlay)
            {
                eventArgs.Handled = true;
                track.PlayCommand.Execute(null);
            }
        }

        static bool IsInteractiveTrackSource(object? source)
        {
            if (source is not Control control)
                return false;

            return IsEditableControl(control)
                || control.GetVisualAncestors().Any(parent => IsEditableControl(parent));
        }

        static bool IsEditableControl(Visual visual) =>
            visual is Button || visual is TextBox || visual is ComboBox;

        static bool IsDisabledDeleteTarget(Grid summary, Point position)
        {
            var delete = summary.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => Avalonia.Automation.AutomationProperties.GetName(button) == UiText.DeleteSong);

            if (delete == null || !delete.IsVisible)
                return false;

            var location = delete.TranslatePoint(default, summary);
            return location != null && new Rect(location.Value, delete.Bounds.Size).Contains(position);
        }

    }
}
