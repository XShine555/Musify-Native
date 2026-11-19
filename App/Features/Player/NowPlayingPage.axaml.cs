using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Features.Player;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components;

namespace Musify.Native.Features.Player
{
    /// <summary>
    /// Full-screen Now playing view. Wide windows show only the artwork and metadata, as the web does;
    /// windows up to 1024 px also show the transport controls and the up-next list.
    /// </summary>
    public partial class NowPlayingPage : UserControl
    {
        const double CompactBreakpoint = 1024;

        MusifyViewModel? _viewModel;

        public event Action? CloseRequested;

        public NowPlayingPage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) => ApplyResponsiveLayout(eventArgs.NewSize);
            DataContextChanged += (_, _) => ObserveViewModel();
            AttachedToVisualTree += (_, _) => ObserveViewModel();
            DetachedFromVisualTree += (_, _) => StopObserving();
            KeyDown += OnPageKeyDown;
            ProgressSlider.AttachPointerInput(() => _viewModel?.Player.SeekCommand.Execute(null));
            ProgressSlider.KeyUp += (_, _) => _viewModel?.Player.SeekCommand.Execute(null);
        }

        public void FocusBackButton() => BackButton.Focus();

        void OnBackClicked(object? sender, RoutedEventArgs eventArgs) => CloseRequested?.Invoke();

        void OnPageKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Escape)
                return;

            CloseRequested?.Invoke();
            eventArgs.Handled = true;
        }

        void ApplyResponsiveLayout(Size size)
        {
            var isCompact = size.Width <= CompactBreakpoint;
            ControlsPanel.IsVisible = isCompact && (_viewModel?.Player.HasCurrentTrack ?? false);
            QueueSection.IsVisible = isCompact && (_viewModel?.Player.HasCurrentTrack ?? false);

            ScreenPanel.Margin = isCompact ? new Thickness(24) : new Thickness(24, 24, 24, 24);
            StagePanel.Spacing = isCompact ? 16 : 20;
            StagePanel.Margin = new Thickness(0, isCompact ? 24 : 0, 0, isCompact ? 0 : 24);

            var artworkSize = isCompact
                ? Math.Max(180, Math.Min(300, size.Width - 48))
                : Math.Max(240, Math.Min(480, Math.Min(size.Width - 64, size.Height - 360)));
            Artwork.Width = Artwork.Height = artworkSize;

            TitleText.MaxWidth = isCompact ? Math.Max(0, size.Width - 48) : Math.Min(600, size.Width * 0.7);
            ArtistText.MaxWidth = TitleText.MaxWidth;
            TitleText.FontSize = isCompact ? 22 : 38;
            TitleText.LineHeight = isCompact ? 28 : 44;
            TitleText.LetterSpacing = isCompact ? -0.2 : -0.8;
            ArtistText.FontSize = isCompact ? 14 : 16;
            ArtistText.LineHeight = isCompact ? 20 : 24;

            // Web: clamp(16px, 7vw, 28px) gap between transport buttons.
            TransportPanel.Spacing = Math.Clamp(size.Width * 0.07, 16, 28);

            BackRow.Margin = isCompact ? new Thickness(0) : new Thickness(0);
            if (!isCompact)
            {
                // Center the artwork block in the remaining height on wide windows.
                StagePanel.Margin = new Thickness(0, Math.Max(0, (size.Height - artworkSize - 220) / 2), 0, 24);
            }
        }

        void ObserveViewModel()
        {
            StopObserving();
            _viewModel = DataContext as MusifyViewModel;

            if (_viewModel == null)
                return;

            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateState();
            ApplyResponsiveLayout(Bounds.Size);
        }

        void StopObserving()
        {
            if (_viewModel == null)
                return;

            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            var propertyName = eventArgs.PropertyName;
            if (propertyName == nameof(PlayerViewModel.IsPlaying)
                || propertyName == nameof(PlayerViewModel.IsShuffle)
                || propertyName == nameof(PlayerViewModel.IsRepeat))
            {
                UpdateState();
            }
            else if (propertyName == nameof(PlayerViewModel.HasCurrentTrack))
            {
                ApplyResponsiveLayout(Bounds.Size);

                // Nothing to show once playback is cleared (for example after signing out).
                if (!_viewModel!.Player.HasCurrentTrack)
                    CloseRequested?.Invoke();
            }
        }

        void UpdateState()
        {
            if (_viewModel == null)
                return;

            PlayIcon.Kind = _viewModel.Player.IsPlaying ? "Pause" : "Play";
            SetAccent(ShuffleIcon, _viewModel.Player.IsShuffle);
            SetAccent(RepeatIcon, _viewModel.Player.IsRepeat);
        }

        static void SetAccent(MusifyIcon icon, bool accent)
        {
            var resource = accent ? "Musify.Brush.Icon.Accent" : "Musify.Brush.Icon.Secondary";

            if (icon.Tag as string == resource)
                return;

            icon.Tag = resource;
            icon.Bind(MusifyIcon.ForegroundProperty, icon.GetResourceObservable(resource));
        }
    }
}
