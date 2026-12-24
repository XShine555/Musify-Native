using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Pages.Player
{
    public partial class NowPlayingPage : View<NowPlayingViewModel>
    {
        NowPlayingViewModel? _observedViewModel;

        public event Action? CloseRequested;

        public NowPlayingPage()
        {
            InitializeComponent();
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

        void ObserveViewModel()
        {
            StopObserving();
            _observedViewModel = ViewModel;

            if (_observedViewModel == null)
                return;

            _observedViewModel.Player.PropertyChanged += OnPlayerPropertyChanged;
            UpdateState();
        }

        void StopObserving()
        {
            if (_observedViewModel == null)
                return;

            _observedViewModel.Player.PropertyChanged -= OnPlayerPropertyChanged;
            _observedViewModel = null;
        }

        void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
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
                if (ViewModel?.Player.HasCurrentTrack == false)
                    CloseRequested?.Invoke();
            }
        }

        void UpdateState()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            PlayIcon.Kind = viewModel.Player.IsPlaying ? IconKind.Pause : IconKind.Play;
            SetAccent(ShuffleIcon, viewModel.Player.IsShuffle);
            SetAccent(RepeatIcon, viewModel.Player.IsRepeat);
        }

        static void SetAccent(MusifyIcon icon, bool accent)
        {
            icon.SetTone(accent ? IconTone.Accent : IconTone.Secondary);
        }
    }
}
