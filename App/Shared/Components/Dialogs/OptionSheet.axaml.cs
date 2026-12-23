using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components.Icons;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components.Dialogs
{
    /// <summary>
    /// A list of options that slides up from the bottom edge over part of the page, the phone form of a dropdown.
    /// </summary>
    public sealed partial class OptionSheet : UserControl
    {
        public const double PhoneMaxWidth = 767;

        const double MaxHeightFraction = 0.72;

        const double DismissDragFraction = 0.3;

        static OptionSheet? _active;

        readonly Stack<(string Title, IReadOnlyList<SheetAction> Actions)> _levels = new();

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

        public static bool IsPhoneWidth(Visual visual) =>
            TopLevel.GetTopLevel(visual) is { } topLevel && topLevel.Bounds.Width <= PhoneMaxWidth;

        public static bool CloseActive()
        {
            if (_active == null)
                return false;

            _active.Close();
            return true;
        }

        public void SetOptions(IEnumerable<DropdownOption>? options)
        {
            ActionList.ItemsSource = null;
            OptionList.ItemsSource = options?.ToArray();
        }

        /// <summary>
        /// Shows a context menu as a sheet on a phone: its items, with a nested list for items that open a submenu.
        /// </summary>
        public static void ShowMenuItems(Visual host, string title, IEnumerable<MenuItem> items)
        {
            if (TopLevel.GetTopLevel(host) is not { } topLevel)
                return;

            var actions = items.Select(ToAction).ToArray();
            if (actions.Length == 0)
                return;

            // The popup needs a place in the visual tree, so the sheet lives in the overlay layer while it is open.
            var overlay = OverlayLayer.GetOverlayLayer(host);
            if (overlay == null)
                return;

            var sheet = new OptionSheet { ShowsSearch = false, ShowsDone = false };
            overlay.Children.Add(sheet);
            sheet.Closed += (_, _) => overlay.Children.Remove(sheet);
            sheet.ShowActions(title, actions);
            sheet.Open(topLevel);
        }

        public static void ShowActionList(Visual host, string title, IReadOnlyList<SheetAction> actions)
        {
            if (TopLevel.GetTopLevel(host) is not { } topLevel || actions.Count == 0)
                return;

            var overlay = OverlayLayer.GetOverlayLayer(host);
            if (overlay == null)
                return;

            var sheet = new OptionSheet { ShowsSearch = false, ShowsDone = false };
            overlay.Children.Add(sheet);
            sheet.Closed += (_, _) => overlay.Children.Remove(sheet);
            sheet.ShowActions(title, actions);
            sheet.Open(topLevel);
        }

        static SheetAction ToAction(MenuItem item)
        {
            var children = item.Items.OfType<MenuItem>().Select(ToAction).ToArray();
            return new SheetAction(
                (item.Header as TextBlock)?.Text ?? item.Header?.ToString() ?? string.Empty,
                (item.Icon as MusifyIcon)?.Kind,
                item.IsEnabled,
                () => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)),
                children.Length > 0 ? children : null);
        }

        void ShowActions(string title, IReadOnlyList<SheetAction> actions)
        {
            Title = title;
            OptionList.ItemsSource = null;
            ActionList.ItemsSource = actions;
            _levels.Clear();
            BackButton.IsVisible = false;
        }

        public void Open(TopLevel? host = null)
        {
            if (SheetPopup.IsOpen || (host ?? TopLevel.GetTopLevel(this)) is not { } topLevel)
                return;

            _active?.Close();
            _active = this;
            _isClosing = false;

            var size = topLevel.Bounds.Size;
            SheetRoot.Width = size.Width;
            SheetRoot.Height = size.Height;
            // Below the phone's own bottom bar (gesture pill or buttons) when the window draws behind it.
            var bottomInset = topLevel.InsetsManager?.SafeAreaPadding.Bottom ?? 0;
            Panel.Padding = new Thickness(8, 12, 8, 16 + bottomInset);
            Panel.MaxHeight = (size.Height - bottomInset) * MaxHeightFraction;
            OptionScroll.MaxHeight = Math.Max(160, Panel.MaxHeight - (SearchBox.IsVisible ? 170 : 110));

            SheetPopup.PlacementTarget = topLevel;
            ApplySystemBarColor(topLevel);
            var animated = MotionSettings.IsEnabled;
            if (animated)
            {
                Panel.Transitions = [new TransformOperationsTransition
                {
                    Property = RenderTransformProperty,
                    Duration = MotionSettings.Sheet,
                    Easing = MotionSettings.EmphasizedDecelerate
                }];
                Scrim.Transitions = [new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = MotionSettings.Base,
                    Easing = MotionSettings.Standard
                }];
                Panel.RenderTransform = TransformOperations.Parse($"translateY({size.Height:0}px)");
                Scrim.Opacity = 0;
            }
            else
            {
                Panel.Transitions = null;
                Scrim.Transitions = null;
                Panel.RenderTransform = null;
                Scrim.Opacity = 1;
            }

            SheetPopup.IsOpen = true;
            Dispatcher.UIThread.Post(() => SheetRoot.Focus(), DispatcherPriority.Input);
            if (!animated)
                return;

            DispatcherTimer.RunOnce(
                () =>
                {
                    if (!SheetPopup.IsOpen || _isClosing)
                        return;

                    Panel.RenderTransform = TransformOperations.Parse("translateY(0px)");
                    Scrim.Opacity = 1;
                },
                TimeSpan.FromMilliseconds(16));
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

            Panel.Transitions = [new TransformOperationsTransition
            {
                Property = RenderTransformProperty,
                Duration = MotionSettings.SheetExit,
                Easing = MotionSettings.EmphasizedAccelerate
            }];
            Panel.RenderTransform = TransformOperations.Parse($"translateY({SheetRoot.Height:0}px)");
            Scrim.Opacity = 0;
            DispatcherTimer.RunOnce(FinishClose, MotionSettings.SheetExit);
        }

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
            Panel.RenderTransform = TransformOperations.Parse($"translateY({offset:0}px)");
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

            Panel.Transitions = [new TransformOperationsTransition
            {
                Property = RenderTransformProperty,
                Duration = MotionSettings.Sheet,
                Easing = MotionSettings.EmphasizedDecelerate
            }];
            Panel.RenderTransform = TransformOperations.Parse("translateY(0px)");
            Scrim.Opacity = 1;
        }

        void OnDragCaptureLost(object? sender, PointerCaptureLostEventArgs eventArgs)
        {
            if (!_isDragging)
                return;

            _isDragging = false;
            Panel.RenderTransform = TransformOperations.Parse("translateY(0px)");
            Scrim.Opacity = 1;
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
            if (_levels.Count == 0)
                return;

            var previous = _levels.Pop();
            Title = previous.Title;
            ActionList.ItemsSource = previous.Actions;
            BackButton.IsVisible = _levels.Count > 0;
        }

        void OnActionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button { DataContext: SheetAction { IsEnabled: true } action })
                return;

            if (action.HasChildren)
            {
                _levels.Push((Title, (IReadOnlyList<SheetAction>)ActionList.ItemsSource!));
                Title = action.Label;
                ActionList.ItemsSource = action.Children;
                BackButton.IsVisible = true;
                return;
            }

            Close();
            action.Invoke?.Invoke();
        }

        void OnDoneClicked(object? sender, RoutedEventArgs eventArgs) => Close();

        void OnSearchTextChanged(object? sender, TextChangedEventArgs eventArgs) =>
            SearchTextChanged?.Invoke(this, EventArgs.Empty);

        void OnOptionClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button { DataContext: DropdownOption { IsEnabled: true } option })
                OptionChosen?.Invoke(this, option);
        }
    }
}
