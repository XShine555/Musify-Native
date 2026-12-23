using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Microsoft.Extensions.Logging;
using Musify.Native.App;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Shared;

namespace Musify.Native.Shell
{
    public partial class MainWindow : Window
    {
        bool _hasCompletedShutdown;

        WindowEdge? _resizeEdge;

        PixelPoint _resizeStartPointer;

        PixelPoint _resizeStartPosition;

        Size _resizeStartSize;

        readonly MainView _view;

        readonly ILogger _logger;

        public MainWindow(AppComposition composition)
            : this(new MainView(composition))
        {
        }

        public MainWindow(MainView view)
        {
            InitializeComponent();
#if !DEBUG
            MinWidth = Musify.Native.Shared.Behaviors.ViewportClasses.DesktopMinWidth;
            MinHeight = Musify.Native.Shared.Behaviors.ViewportClasses.DesktopMinHeight;
#endif
            _view = view;
            _logger = view.Logger;
            ApplicationHost.Content = view;
            Closing += OnClosing;
            Opened += (_, _) => HideSystemBorder();
            TitleBar.SizeChanged += (_, _) => UpdateCaptionInset();
            PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.Property == WindowStateProperty)
                    UpdateCaptionState();
            };
            UpdateCaptionState();
        }

        const int DwmwaBorderColor = 34;

        const int DwmColorNone = unchecked((int)0xFFFFFFFE);

        // Windows 11 draws a 1px DWM frame around borderless windows; asking DWM for no border color removes it
        // while keeping the resize frame. Older Windows versions have no such frame, so there is nothing to do.
        void HideSystemBorder()
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
                return;

            var handle = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (handle == IntPtr.Zero)
                return;

            var color = DwmColorNone;
            var result = DwmSetWindowAttribute(handle, DwmwaBorderColor, ref color, sizeof(int));
            if (result != 0)
                _logger.LogDebug("Could not hide the window border (HRESULT {Result:X8}).", result);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        void OnMinimizeClicked(object? sender, RoutedEventArgs eventArgs) => WindowState = WindowState.Minimized;

        void OnMaximizeClicked(object? sender, RoutedEventArgs eventArgs) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        void OnResizeGripPressed(object? sender, PointerPressedEventArgs eventArgs)
        {
            if (sender is not Border { Tag: string edgeName } grip)
                return;

            if (!eventArgs.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)
                return;

            eventArgs.Pointer.Capture(grip);
            _resizeEdge = Enum.Parse<WindowEdge>(edgeName);
            _resizeStartPointer = grip.PointToScreen(eventArgs.GetPosition(grip));
            _resizeStartPosition = Position;
            _resizeStartSize = new Size(Width, Height);
            eventArgs.Handled = true;
        }

        void OnResizeGripMoved(object? sender, PointerEventArgs eventArgs)
        {
            if (!_resizeEdge.HasValue || sender is not Border grip)
                return;

            var pointer = grip.PointToScreen(eventArgs.GetPosition(grip));
            var scale = RenderScaling;
            var deltaX = (pointer.X - _resizeStartPointer.X) / scale;
            var deltaY = (pointer.Y - _resizeStartPointer.Y) / scale;
            var edge = _resizeEdge.Value;
            var movesWest = edge == WindowEdge.West || edge == WindowEdge.NorthWest || edge == WindowEdge.SouthWest;
            var movesEast = edge == WindowEdge.East || edge == WindowEdge.NorthEast || edge == WindowEdge.SouthEast;
            var movesNorth = edge == WindowEdge.North || edge == WindowEdge.NorthWest || edge == WindowEdge.NorthEast;
            var movesSouth = edge == WindowEdge.South || edge == WindowEdge.SouthWest || edge == WindowEdge.SouthEast;
            var width = _resizeStartSize.Width;
            var height = _resizeStartSize.Height;
            var left = _resizeStartPosition.X;
            var top = _resizeStartPosition.Y;
            if (movesEast)
                width = Math.Max(MinWidth, _resizeStartSize.Width + deltaX);

            if (movesWest)
            {
                width = Math.Max(MinWidth, _resizeStartSize.Width - deltaX);
                left = _resizeStartPosition.X + (int)Math.Round((_resizeStartSize.Width - width) * scale);
            }

            if (movesSouth)
                height = Math.Max(MinHeight, _resizeStartSize.Height + deltaY);

            if (movesNorth)
            {
                height = Math.Max(MinHeight, _resizeStartSize.Height - deltaY);
                top = _resizeStartPosition.Y + (int)Math.Round((_resizeStartSize.Height - height) * scale);
            }

            Width = width;
            Height = height;
            Position = new PixelPoint(left, top);
        }

        void OnResizeGripReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            _resizeEdge = null;
            eventArgs.Pointer.Capture(null);
        }

        void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => Close();

        void UpdateCaptionState()
        {
            var maximized = WindowState == WindowState.Maximized;

            MaximizeGlyph.Data = Geometry.Parse(maximized
                ? "M4.5,2.5 L11.5,2.5 L11.5,9.5 M2.5,4.5 L9.5,4.5 L9.5,11.5 L2.5,11.5 Z"
                : "M2.5,2.5 L11.5,2.5 L11.5,11.5 L2.5,11.5 Z");
            AutomationProperties.SetName(MaximizeButton, maximized ? UiText.RestoreWindow : UiText.MaximizeWindow);

            ResizeGrips.IsVisible = WindowState == WindowState.Normal;
            WindowLayout.Classes.Set("fullscreen", WindowState == WindowState.FullScreen);
            UpdateCaptionInset();
        }

        void UpdateCaptionInset() =>
            _view.SetCaptionInset(TitleBar.IsVisible ? TitleBar.Bounds.Width + TitleBar.Margin.Right : 0);

        void OnClosing(object? sender, WindowClosingEventArgs eventArgs)
        {
            if (_hasCompletedShutdown)
            {
                return;
            }

            eventArgs.Cancel = true;
            Hide();

            EventTask.Run(CompleteShutdownAsync, _logger, "Native shutdown cleanup");
        }

        async Task CompleteShutdownAsync()
        {
            try
            {
                await _view.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            }
            finally
            {
                _hasCompletedShutdown = true;
                Close();
            }
        }
    }
}
