using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Native.App;

namespace Native.Shell
{
    public partial class MainWindow : Window
    {
        private const double CaptionControlsWidth = 138;

        private const double CaptionEdgeSpacing = 40;

        private const double CaptionButtonHeight = 32;

        private bool _hasCompletedShutdown;

        private readonly MainView _view;

        public MainWindow(AppComposition composition)
            : this(new MainView(composition))
        {
        }

        public MainWindow(MainView view)
        {
            InitializeComponent();
            _view = view;
            ApplicationHost.Content = view;
            Closing += OnClosing;
            SizeChanged += (_, _) => UpdateCaptionState();
            PropertyChanged += (_, eventArgs) =>
            {
                if (eventArgs.Property == WindowStateProperty)
                    UpdateCaptionState();
            };
            UpdateCaptionState();
        }

        private void OnMinimizeClicked(object? sender, RoutedEventArgs eventArgs) => WindowState = WindowState.Minimized;

        private void OnMaximizeClicked(object? sender, RoutedEventArgs eventArgs) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void OnCloseClicked(object? sender, RoutedEventArgs eventArgs) => Close();

        private void UpdateCaptionState()
        {
            var maximized = WindowState == WindowState.Maximized;

            MaximizeGlyph.Data = Geometry.Parse(maximized
                ? "M4.5,2.5 L11.5,2.5 L11.5,9.5 M2.5,4.5 L9.5,4.5 L9.5,11.5 L2.5,11.5 Z"
                : "M2.5,2.5 L11.5,2.5 L11.5,11.5 L2.5,11.5 Z");
            AutomationProperties.SetName(MaximizeButton, maximized ? "Restore window" : "Maximize window");
            ToolTip.SetTip(MaximizeButton, maximized ? "Restore" : "Maximize");

            TitleBar.IsVisible = WindowState != WindowState.FullScreen;
            var integrated = Bounds.Width > 1024;
            var captionHeight = integrated ? 94 : 32;
            TitleBar.Height = captionHeight;
            TitleBar.Width = integrated ? CaptionControlsWidth : double.NaN;
            TitleBar.Margin = integrated ? new Thickness(0, 0, CaptionEdgeSpacing, 0) : new Thickness(0);

            TitleBar.HorizontalAlignment = integrated
                ? Avalonia.Layout.HorizontalAlignment.Right
                : Avalonia.Layout.HorizontalAlignment.Stretch;
            CompactBrand.IsVisible = !integrated;
            MinimizeButton.Height = MaximizeButton.Height = CloseButton.Height = CaptionButtonHeight;
            WindowLayout.RowDefinitions[0].Height = new GridLength(TitleBar.IsVisible && !integrated ? 32 : 0);

            ExtendClientAreaTitleBarHeightHint = captionHeight;
            _view.SetDesktopHeader(
                integrated,
                TitleBar.IsVisible ? CaptionControlsWidth + (integrated ? CaptionEdgeSpacing : 0) : 0);
        }

        private async void OnClosing(object? sender, WindowClosingEventArgs eventArgs)
        {
            if (_hasCompletedShutdown)
            {
                return;
            }

            eventArgs.Cancel = true;
            IsEnabled = false;

            try
            {
                // Give listening progress a bounded opportunity to finish before the desktop lifetime ends.
                await _view.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine($"Native shutdown cleanup: {error.GetType().Name}.");
            }
            finally
            {
                _hasCompletedShutdown = true;
                Close();
            }
        }
    }
}
