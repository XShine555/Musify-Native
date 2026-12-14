using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Musify.Native.Shared.Components
{
    public partial class LoadingIndicator : UserControl
    {
        public static readonly StyledProperty<bool> IsActiveProperty =
            AvaloniaProperty.Register<LoadingIndicator, bool>(nameof(IsActive));

        // Page indicators that are currently attached and active. The shell indicator hides
        // while any of them is running so two spinners never stack over the same page.
        static readonly HashSet<LoadingIndicator> _activePageIndicators = [];

        static event Action? ActivePageIndicatorsChanged;

        readonly DispatcherTimer _reveal = new DispatcherTimer();

        bool _isAttached;

        public TimeSpan Delay { get; set; }

        public bool YieldsToPageIndicators { get; set; }

        public bool IsActive
        {
            get => GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public LoadingIndicator()
        {
            InitializeComponent();
            IsVisible = false;
            _reveal.Tick += (_, _) =>
            {
                _reveal.Stop();
                IsVisible = true;
            };
            AttachedToVisualTree += (_, _) =>
            {
                _isAttached = true;
                if (YieldsToPageIndicators)
                    ActivePageIndicatorsChanged += UpdateVisibility;
                UpdateVisibility();
            };
            DetachedFromVisualTree += (_, _) =>
            {
                _isAttached = false;
                if (YieldsToPageIndicators)
                    ActivePageIndicatorsChanged -= UpdateVisibility;
                UpdateVisibility();
            };
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsActiveProperty)
                UpdateVisibility();
            else if (change.Property == IsVisibleProperty)
                Classes.Set("loading-visible", IsVisible);
        }

        void UpdateVisibility()
        {
            if (!YieldsToPageIndicators)
                TrackPageIndicator(_isAttached && IsActive);

            var shouldShow = _isAttached && IsActive
                && (!YieldsToPageIndicators || _activePageIndicators.Count == 0);

            if (shouldShow && (IsVisible || _reveal.IsEnabled))
                return;

            _reveal.Stop();
            IsVisible = shouldShow && Delay == TimeSpan.Zero;
            if (shouldShow && Delay > TimeSpan.Zero)
            {
                _reveal.Interval = Delay;
                _reveal.Start();
            }
        }

        void TrackPageIndicator(bool isActive)
        {
            var changed = isActive ? _activePageIndicators.Add(this) : _activePageIndicators.Remove(this);
            if (changed)
                ActivePageIndicatorsChanged?.Invoke();
        }
    }
}
