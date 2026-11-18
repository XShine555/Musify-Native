using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Native.Core.Features.Player;
using Native.Core.ViewModels;
using Native.Shared.Behaviors;

namespace Native.Shared.Components
{
    public partial class PlayerBar : UserControl
    {
        private MusifyViewModel? _viewModel;

        public event Action? QueueRequested;

        public event Action? NowPlayingRequested;

        public PlayerBar()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            AttachedToVisualTree += (_, _) => ObserveViewModel();
            DetachedFromVisualTree += (_, _) => StopObserving();

            ProgressSlider.AttachPointerInput(() => (DataContext as MusifyViewModel)?.Player.SeekCommand.Execute(null));
            VolumeSlider.AttachPointerInput(null);
            ProgressSlider.KeyUp += (_, _) => (DataContext as MusifyViewModel)?.Player.SeekCommand.Execute(null);

            // Breakpoint sizes are styles in PlayerBar.axaml; only grid definitions, which styles cannot set, are applied here.
            PlayerSurface.Classes.CollectionChanged += (_, _) => ApplyGridDefinitions();
            ApplyGridDefinitions();
        }

        /// <summary>
        /// Sets the grid column and row sizes for the current breakpoint. Avalonia exposes grid definitions as
        /// read-only collections, so these sizes cannot be declared in styles. They follow the same viewport class
        /// that the styles use, so the two never disagree.
        /// </summary>
        private void ApplyGridDefinitions()
        {
            var isCompact = PlayerSurface.Classes.Contains(ViewportClasses.NarrowClass);

            RootGrid.ColumnDefinitions[0].Width = new GridLength(isCompact ? 1 : 275, GridUnitType.Star);
            RootGrid.ColumnDefinitions[1].Width = isCompact
                ? GridLength.Auto
                : new GridLength(396, GridUnitType.Star);
            RootGrid.ColumnDefinitions[2].Width = isCompact
                ? new GridLength(0)
                : new GridLength(235, GridUnitType.Star);

            CurrentTrackPanel.ColumnDefinitions[0].Width = new GridLength(isCompact ? 48 : 56);
            CurrentTrackPanel.ColumnDefinitions[1].Width = isCompact
                ? new GridLength(1, GridUnitType.Star)
                : GridLength.Auto;

            PlaybackPanel.RowDefinitions[0].Height = new GridLength(isCompact ? 48 : 40);
            PlaybackPanel.RowDefinitions[1].Height = new GridLength(isCompact ? 0 : 14);
        }

        private void OnQueueClicked(object? sender, RoutedEventArgs eventArgs) => QueueRequested?.Invoke();

        private void OnCoverPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (eventArgs.InitialPressMouseButton != MouseButton.Left)
                return;

            NowPlayingRequested?.Invoke();
            eventArgs.Handled = true;
        }

        private void OnCoverKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key is not (Key.Enter or Key.Space))
                return;

            NowPlayingRequested?.Invoke();
            eventArgs.Handled = true;
        }

        private void OnDataContextChanged(object? sender, EventArgs eventArgs)
        {
            ObserveViewModel();
        }

        private void ObserveViewModel()
        {
            StopObserving();
            _viewModel = DataContext as MusifyViewModel;

            if (_viewModel is null)
                return;

            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateIconStates();
        }

        private void StopObserving()
        {
            if (_viewModel is not null)
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName is nameof(PlayerViewModel.CurrentTrack)
                or nameof(PlayerViewModel.IsPlaying)
                or nameof(PlayerViewModel.Volume)
                or nameof(PlayerViewModel.IsShuffle)
                or nameof(PlayerViewModel.IsRepeat))
                UpdateIconStates();
        }

        private void UpdateIconStates()
        {
            if (_viewModel is null)
                return;

            UpdatePlaybackIcon(_viewModel.Player.IsPlaying);
            BindIconColor(ShuffleActionIcon, _viewModel.Player.IsShuffle);
            BindIconColor(RepeatActionIcon, _viewModel.Player.IsRepeat);
            VolumeIcon.Kind = _viewModel.Player.Volume <= 0
                ? "VolumeOff"
                : _viewModel.Player.Volume <= 0.5 ? "VolumeDown" : "Volume";
        }

        private static void BindIconColor(MusifyIcon icon, bool accent)
        {
            var resource = accent ? "Musify.Brush.Icon.Accent" : "Musify.Brush.Icon.Secondary";

            if (icon.Tag as string == resource)
                return;

            icon.Tag = resource;
            icon.Bind(MusifyIcon.ForegroundProperty, icon.GetResourceObservable(resource));
        }

        private void UpdatePlaybackIcon(bool isPlaying) => PlaybackActionIcon.Kind = isPlaying ? "Pause" : "Play";
    }
}
