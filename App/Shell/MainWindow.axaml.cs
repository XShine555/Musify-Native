using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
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
            _logger = view.Logger;
            ApplicationHost.Content = view;
            Closing += OnClosing;
            TitleBar.SizeChanged += (_, _) => UpdateCaptionInset();
            PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.Property == WindowStateProperty)
                    UpdateCaptionState();
            };
            UpdateCaptionState();
        }

        void OnMinimizeClicked(object? sender, RoutedEventArgs eventArgs) => WindowState = WindowState.Minimized;

        void OnMaximizeClicked(object? sender, RoutedEventArgs eventArgs) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => Close();

        void UpdateCaptionState()
        {
            var maximized = WindowState == WindowState.Maximized;

            MaximizeGlyph.Data = Geometry.Parse(maximized
                ? "M4.5,2.5 L11.5,2.5 L11.5,9.5 M2.5,4.5 L9.5,4.5 L9.5,11.5 L2.5,11.5 Z"
                : "M2.5,2.5 L11.5,2.5 L11.5,11.5 L2.5,11.5 Z");
            AutomationProperties.SetName(MaximizeButton, maximized ? UiText.RestoreWindow : UiText.MaximizeWindow);
            ToolTip.SetTip(MaximizeButton, maximized ? UiText.Restore : UiText.Maximize);

            WindowLayout.Classes.Set("fullscreen", WindowState == WindowState.FullScreen);
            UpdateCaptionInset();
        }

        // The top bar leaves room for the caption buttons, wherever the styles put them.
        void UpdateCaptionInset() =>
            _view.SetCaptionInset(TitleBar.IsVisible ? TitleBar.Bounds.Width + TitleBar.Margin.Right : 0);

        void OnClosing(object? sender, WindowClosingEventArgs eventArgs)
        {
            if (_hasCompletedShutdown)
            {
                return;
            }

            eventArgs.Cancel = true;
            // Hide instead of disabling: IsEnabled = false switches every control to its
            // :disabled style (light Fluent backgrounds) while the cleanup below runs.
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
