using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Player
{
    public partial class NowPlayingPage : View<MusifyViewModel>
    {
        const double CompactBreakpoint = 1024;

        MusifyViewModel? _observedViewModel;

        public event Action? CloseRequested;

        public NowPlayingPage()
        {
            InitializeComponent();
            SizeChanged += (_, eventArgs) => ApplyResponsiveLayout(eventArgs.NewSize);
            DataContextChanged += (_, _) => ObserveViewModel();
            AttachedToVisualTree += (_, _) => ObserveViewModel();
            DetachedFromVisualTree += (_, _) => StopObserving();
            KeyDown += OnPageKeyDown;
            ProgressSlider.AttachPointerInput(() => ViewModel?.Player.SeekCommand.Execute(null));
            ProgressSlider.KeyUp += (_, _) => ViewModel?.Player.SeekCommand.Execute(null);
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
            ControlsPanel.IsVisible = isCompact && (ViewModel?.Player.HasCurrentTrack ?? false);
            QueueSection.IsVisible = isCompact && (ViewModel?.Player.HasCurrentTrack ?? false);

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

            TransportPanel.Spacing = Math.Clamp(size.Width * 0.07, 16, 28);

            BackRow.Margin = isCompact ? new Thickness(0) : new Thickness(0);
            if (!isCompact)
            {
                StagePanel.Margin = new Thickness(0, Math.Max(0, (size.Height - artworkSize - 220) / 2), 0, 24);
            }
        }

        void ObserveViewModel()
        {
            StopObserving();
            _observedViewModel = ViewModel;

            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateState();
            ApplyResponsiveLayout(Bounds.Size);
        }

        void StopObserving()
        {
            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _observedViewModel = null;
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

                if (ViewModel?.Player.HasCurrentTrack == false)
                    CloseRequested?.Invoke();
            }
        }

        void UpdateState()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            PlayIcon.Kind = viewModel.Player.IsPlaying ? "Pause" : "Play";
            SetAccent(ShuffleIcon, viewModel.Player.IsShuffle);
            SetAccent(RepeatIcon, viewModel.Player.IsRepeat);
        }

        static void SetAccent(MusifyIcon icon, bool accent)
        {
            icon.SetTone(accent ? IconTone.Accent : IconTone.Secondary);
        }
    }
}
