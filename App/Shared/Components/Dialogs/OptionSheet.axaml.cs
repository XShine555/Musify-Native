using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Dialogs
{
    public sealed partial class OptionSheet : UserControl
    {
        const double MaxHeightFraction = 0.72;

        const double DismissDragFraction = 0.3;

        const double MinimumListHeight = 160;

        const double HeaderHeight = 110;

        const double HeaderHeightWithSearch = 170;

        static readonly TimeSpan _firstFrameDelay = TimeSpan.FromMilliseconds(16);

        static OptionSheet? _active;

        readonly Stack<SheetLevel> _levels = new Stack<SheetLevel>();

        IReadOnlyList<SheetAction> _actions = [];

        bool _isClosing;

        TopLevel? _host;

        Color? _previousSystemBarColor;

        double _dragStartY;

        bool _isDragging;

        public OptionSheet()
        {
            InitializeComponent();
        }

        public event EventHandler<DropdownOption>? OptionChosen;

        public event EventHandler? SearchTextChanged;

        public event EventHandler? Closed;

        public static bool IsAnyOpen => _active != null;

        public bool IsOpen => SheetPopup.IsOpen;

        public string Title
        {
            get => TitleText.Text ?? string.Empty;
            set => TitleText.Text = value;
        }

        public bool ShowsSearch
        {
            get => SearchBox.IsVisible;
            set => SearchBox.IsVisible = value;
        }

        public string? SearchPlaceholder
        {
            get => SearchInput.PlaceholderText;
            set => SearchInput.PlaceholderText = value;
        }

        public bool ShowsDone
        {
            get => DoneButton.IsVisible;
            set => DoneButton.IsVisible = value;
        }

        public string SearchText
        {
            get => SearchInput.Text ?? string.Empty;
            set
            {
                if (SearchInput.Text != value)
                    SearchInput.Text = value;
            }
        }

        public static bool CloseActive()
        {
            if (_active == null)
                return false;

            _active.Close();
            return true;
        }

        public void SetOptions(IEnumerable<DropdownOption>? options)
        {
            _actions = [];
            ActionList.ItemsSource = null;
            OptionList.ItemsSource = options?.ToArray();
        }

        public static void ShowMenuItems(Visual host, string title, IEnumerable<MenuItem> items) =>
            ShowActionList(host, title, items.Select(ToAction).ToArray());

        public static void ShowActionList(Visual host, string title, IReadOnlyList<SheetAction> actions)
        {
            var topLevel = TopLevel.GetTopLevel(host);
            var overlay = OverlayLayer.GetOverlayLayer(host);
            if (topLevel == null || overlay == null || actions.Count == 0)
                return;

            var sheet = new OptionSheet { ShowsSearch = false, ShowsDone = false };
            overlay.Children.Add(sheet);
            sheet.Closed += (_, _) => overlay.Children.Remove(sheet);
            sheet.ShowActions(title, actions);
            sheet.Open(topLevel);
        }

        static SheetAction ToAction(MenuItem item) => new SheetAction(
            item.Header is TextBlock header ? header.Text ?? string.Empty : item.Header?.ToString() ?? string.Empty,
            item.Icon is MusifyIcon icon ? icon.Kind : null,
            item.IsEnabled,
            () => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)),
            item.Items.OfType<MenuItem>().Select(ToAction).ToArray());

        void ShowActions(string title, IReadOnlyList<SheetAction> actions)
        {
            OptionList.ItemsSource = null;
            _levels.Clear();
            ShowLevel(new SheetLevel(title, actions));
        }

        void ShowLevel(SheetLevel level)
        {
            _actions = level.Actions;
            Title = level.Title;
            ActionList.ItemsSource = level.Actions;
            BackButton.IsVisible = _levels.Count > 0;
        }

        public void Open()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel != null)
                Open(topLevel);
        }

        public void Close()
        {
            if (!SheetPopup.IsOpen || _isClosing)
                return;

            _isClosing = true;
            if (ReferenceEquals(_active, this))
                _active = null;

            if (!MotionSettings.IsEnabled)
            {
                FinishClose();
                return;
            }

            Panel.Transitions = [CreatePanelTransition(MotionSettings.SheetExit, MotionSettings.EmphasizedAccelerate)];
            MovePanel(SheetRoot.Height);
            Scrim.Opacity = 0;
            DispatcherTimer.RunOnce(FinishClose, MotionSettings.SheetExit);
        }

        void Open(TopLevel topLevel)
        {
            if (SheetPopup.IsOpen)
                return;

            _active?.Close();
            _active = this;
            _isClosing = false;

            FitTo(topLevel);
            SheetPopup.PlacementTarget = topLevel;
            ApplySystemBarColor(topLevel);
            if (MotionSettings.IsEnabled)
                StartBelowTheEdge();
            else
                ShowWithoutMotion();

            SheetPopup.IsOpen = true;
            Dispatcher.UIThread.Post(() => SheetRoot.Focus(), DispatcherPriority.Input);
            if (MotionSettings.IsEnabled)
                DispatcherTimer.RunOnce(SlideIn, _firstFrameDelay);
        }

        void FitTo(TopLevel topLevel)
        {
            var size = topLevel.Bounds.Size;
            SheetRoot.Width = size.Width;
            SheetRoot.Height = size.Height;

            var bottomInset = topLevel.InsetsManager?.SafeAreaPadding.Bottom ?? 0;
            Panel.Padding = new Thickness(8, 12, 8, 16 + bottomInset);
            Panel.MaxHeight = (size.Height - bottomInset) * MaxHeightFraction;
            OptionScroll.MaxHeight = Math.Max(
                MinimumListHeight,
                Panel.MaxHeight - (SearchBox.IsVisible ? HeaderHeightWithSearch : HeaderHeight));
        }

        void StartBelowTheEdge()
        {
            Panel.Transitions = [CreatePanelTransition(MotionSettings.Sheet, MotionSettings.EmphasizedDecelerate)];
            Scrim.Transitions =
            [
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = MotionSettings.Base,
                    Easing = MotionSettings.Standard
                }
            ];
            MovePanel(SheetRoot.Height);
            Scrim.Opacity = 0;
        }

        void ShowWithoutMotion()
        {
            Panel.Transitions = null;
            Scrim.Transitions = null;
            Panel.RenderTransform = null;
            Scrim.Opacity = 1;
        }

        void SlideIn()
        {
            if (SheetPopup.IsOpen && !_isClosing)
                ShowAtRest();
        }

        void ShowAtRest()
        {
            MovePanel(0);
            Scrim.Opacity = 1;
        }

        void MovePanel(double offset) => Panel.RenderTransform = TransformOperations.Parse($"translateY({offset:0}px)");

        static TransformOperationsTransition CreatePanelTransition(TimeSpan duration, Easing easing) =>
            new TransformOperationsTransition
            {
                Property = RenderTransformProperty,
                Duration = duration,
                Easing = easing
            };

        void ApplySystemBarColor(TopLevel topLevel)
        {
            _host = topLevel;
            var insets = topLevel.InsetsManager;
            if (insets == null || !this.TryFindResource("Musify.Brush.Background.Dropdown", ActualThemeVariant, out var resource)
                || resource is not ISolidColorBrush brush)
                return;

            _previousSystemBarColor = insets.SystemBarColor;
            insets.SystemBarColor = brush.Color;
        }

        void RestoreSystemBarColor()
        {
            var insets = _host?.InsetsManager;
            if (insets != null && _previousSystemBarColor.HasValue)
                insets.SystemBarColor = _previousSystemBarColor.Value;

            _previousSystemBarColor = null;
            _host = null;
        }

        void OnDragPressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            if (_isClosing)
                return;

            _isDragging = true;
            _dragStartY = eventArgs.GetPosition(SheetRoot).Y;
            Panel.Transitions = null;
            eventArgs.Pointer.Capture((IInputElement?)sender);
        }

        void OnDragMoved(object? sender, PointerEventArgs eventArgs)
        {
            if (!_isDragging)
                return;

            var offset = Math.Max(0, eventArgs.GetPosition(SheetRoot).Y - _dragStartY);
            MovePanel(offset);
            Scrim.Opacity = Math.Clamp(1 - offset / Math.Max(1, Panel.Bounds.Height), 0, 1);
        }

        void OnDragReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (!_isDragging)
                return;

            _isDragging = false;
            eventArgs.Pointer.Capture(null);
            var offset = Math.Max(0, eventArgs.GetPosition(SheetRoot).Y - _dragStartY);
            if (offset > Panel.Bounds.Height * DismissDragFraction)
            {
                Close();
                return;
            }

            Panel.Transitions = [CreatePanelTransition(MotionSettings.Sheet, MotionSettings.EmphasizedDecelerate)];
            ShowAtRest();
        }

        void OnDragCaptureLost(object? sender, PointerCaptureLostEventArgs eventArgs)
        {
            if (!_isDragging)
                return;

            _isDragging = false;
            ShowAtRest();
        }

        void FinishClose()
        {
            RestoreSystemBarColor();
            SheetPopup.IsOpen = false;
            _isClosing = false;
            SearchInput.Text = string.Empty;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        void OnSheetKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Escape)
                return;

            Close();
            eventArgs.Handled = true;
        }

        void OnScrimTapped(object? sender, TappedEventArgs eventArgs) => Close();

        void OnBackClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (_levels.Count > 0)
                ShowLevel(_levels.Pop());
        }

        void OnActionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button button || button.DataContext is not SheetAction action || !action.IsEnabled)
                return;

            if (action.HasChildren)
            {
                _levels.Push(new SheetLevel(Title, _actions));
                ShowLevel(new SheetLevel(action.Label, action.Children));
                return;
            }

            Close();
            action.Invoke();
        }

        void OnDoneClicked(object? sender, RoutedEventArgs eventArgs) => Close();

        void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) =>
            SearchTextChanged?.Invoke(this, EventArgs.Empty);

        void OnOptionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.DataContext is DropdownOption option && option.IsEnabled)
                OptionChosen?.Invoke(this, option);
        }
    }
}
