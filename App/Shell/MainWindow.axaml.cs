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
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shell
{
    public partial class MainWindow : Window
    {
        bool _hasCompletedShutdown;

        readonly MainView _view;

        readonly ILogger _logger;

        public MainWindow(AppComposition composition)
            : this(new MainView(composition))
        {
        }

        public MainWindow(MainView view)
        {
            InitializeComponent();
            _view = view;
            ApplyLimits(view.Composition.ViewportLimits);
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

        void ApplyLimits(ViewportLimits limits)
        {
            ViewportClasses.SetLimits(this, limits);
            MinWidth = Math.Max(MinWidth, limits.MinWidth);
            MinHeight = Math.Max(MinHeight, limits.MinHeight);
        }

        const int DwmwaBorderColor = 34;

        const int DwmColorNone = unchecked((int)0xFFFFFFFE);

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
            if (sender is not Border grip || grip.Tag is not WindowEdge edge)
                return;

            if (!eventArgs.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)
                return;

            BeginResizeDrag(edge, eventArgs);
            eventArgs.Handled = true;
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
                _view.Dispose();
                await _view.Composition.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            }
            finally
            {
                _hasCompletedShutdown = true;
                Close();
            }
        }
    }
}
