using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Music;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Music
{
    public partial class MusicPage : View<MusifyViewModel>
    {
        const double LoadMoreThresholdPixels = 240;

        MusicLibraryViewModel? _music;

        bool _updatingFilters;

        public MusicPage()
        {
            InitializeComponent();
            DesktopMusicScroll.ScrollChanged += OnTracksScrollChanged;
            MobileTracksScroll.ScrollChanged += OnTracksScrollChanged;
            StatusFilter.AddHandler(KeyDownEvent, OnFilterArrowKey, RoutingStrategies.Tunnel);

            DataContextChanged += (_, _) => BindViewModel();

            AttachedToVisualTree += (_, _) =>
            {
                BindViewModel();
                _music?.Activate();
            };

            DetachedFromVisualTree += (_, _) =>
            {
                _music?.Deactivate();
                UnbindViewModel();
            };
        }

        static void OnFilterArrowKey(object? sender, KeyEventArgs eventArgs)
        {
            if (sender is ComboBox filter && !filter.IsDropDownOpen && eventArgs.KeyModifiers == KeyModifiers.None
                && (eventArgs.Key == Key.Down || eventArgs.Key == Key.Up))
            {
                filter.IsDropDownOpen = true;
                eventArgs.Handled = true;
            }
        }

        void OnTracksScrollChanged(object? sender, ScrollChangedEventArgs eventArgs)
        {
            if (sender is ScrollViewer scroll && scroll.IsEffectivelyVisible && scroll.Viewport.Height > 0
                && scroll.Extent.Height > 0
                && scroll.Extent.Height - scroll.Viewport.Height - scroll.Offset.Y <= LoadMoreThresholdPixels)
            {
                _music?.RequestNextPage();
            }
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

        void OnMusicPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(MusicLibraryViewModel.SearchText)
                || eventArgs.PropertyName == nameof(MusicLibraryViewModel.SelectedGenre)
                || eventArgs.PropertyName == nameof(MusicLibraryViewModel.SelectedStatus))
            {
                DesktopMusicScroll.Offset = default;
                MobileTracksScroll.Offset = default;
            }

            if (eventArgs.PropertyName == nameof(MusicLibraryViewModel.SelectedStatus))
                SyncFilterControls();
        }

        void SyncFilterControls()
        {
            if (_music == null)
                return;

            _updatingFilters = true;
            try
            {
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
