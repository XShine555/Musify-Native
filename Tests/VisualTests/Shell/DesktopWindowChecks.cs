using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Musify.Native;
using Musify.Native.Core.Localization;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Layout;
using Musify.Native.Shared.Components.Navigation;

namespace Musify.Native.VisualTests.Shell
{
    static class DesktopWindowChecks
    {
        public static void Run(string directory)
        {
            foreach (var theme in new[] { ThemeVariant.Dark, ThemeVariant.Light })
            {
                Application.Current!.RequestedThemeVariant = theme;
                using var fixture = new VisualFixture(VisualState.Filled);
                var view = new MainView(fixture.Composition);
                var window = new MainWindow(view);
                window.Show();
                VisualHarness.Pump(window);

                var titleBar = window.FindControl<Grid>("TitleBar")!;
                var maximize = window.FindControl<Button>("MaximizeButton")!;
                var minimize = window.FindControl<Button>("MinimizeButton")!;
                var close = window.FindControl<Button>("CloseButton")!;
                var captionButtons = window.FindControl<StackPanel>("CaptionButtons")!;
                Check(
                    window.WindowDecorations == WindowDecorations.None && window.ExtendClientAreaToDecorationsHint,
                    "Desktop uses an app-owned titlebar");
                Check(
                    WindowDecorationProperties.GetElementRole(titleBar) == WindowDecorationsElementRole.TitleBar,
                    "The titlebar delegates dragging and double-click handling to the window system");
                Check(
                    WindowDecorationProperties.GetElementRole(captionButtons) == WindowDecorationsElementRole.User,
                    "Caption buttons receive pointer input instead of dragging the window");

                var topBar = view.FindControl<TopBar>("TopBar")!;
                var searchSurface = topBar.FindControl<Border>("SearchSurface")!;
                var search = topBar.FindControl<TextBox>("SearchInput")!;
                Check(
                    titleBar.Bounds.Height == 94 && view.Bounds.Height > 700,
                    "The integrated header retains the web's 94 px application row");
                Check(
                    topBar.FindControl<StackPanel>("GreetingPanel")!.IsEffectivelyVisible
                        && topBar.FindControl<TextBlock>("AccountNameText")!.IsEffectivelyVisible,
                    "The web greeting, subtitle and account name remain visible");
                Check(
                    searchSurface.Parent is LeadingPriorityPanel && searchSurface.Bounds.Width == 350,
                    "Search keeps the web position and width");

                var searchBounds = searchSurface.TranslatePoint(default, window)!.Value;
                var captionBounds = maximize.TranslatePoint(default, window)!.Value;
                Check(
                    Math.Abs(
                        searchBounds.Y + searchSurface.Bounds.Height / 2 - (captionBounds.Y + maximize.Bounds.Height / 2))
                        < 1,
                    "Search and caption controls share the same vertical center");

                var actions = topBar.FindControl<StackPanel>("ActionsPanel")!;
                var actionsRight = actions.TranslatePoint(new Point(actions.Bounds.Width, 0), window)!.Value.X;
                var captionLeft = minimize.TranslatePoint(default, window)!.Value.X;
                var captionRight = close.TranslatePoint(new Point(close.Bounds.Width, 0), window)!.Value.X;
                Check(
                    Math.Abs(captionLeft - actionsRight) < 1 && Math.Abs(window.Bounds.Width - captionRight - 24) < 1,
                    "Caption controls follow the header actions and keep 24 px to the window edge");
                Check(
                    maximize.Bounds.Height == 32 && minimize.Bounds.Height == 32 && close.Bounds.Height == 32,
                    "Caption button backgrounds remain compact within the header");
                Check(
                    WindowDecorationProperties.GetElementRole(searchSurface) == WindowDecorationsElementRole.User
                        && WindowDecorationProperties.GetElementRole(actions) == WindowDecorationsElementRole.User,
                    "Interactive header controls remain in the client area");

                window.MouseDown(search.TranslatePoint(new Point(20, 10), window)!.Value, MouseButton.Left);
                window.MouseUp(search.TranslatePoint(new Point(20, 10), window)!.Value, MouseButton.Left);
                window.KeyTextInput("header input");
                Check(search.Text == "header input", "The integrated search accepts pointer focus and typing");
                search.Text = string.Empty;
                Save(window, directory, "native-desktop-window-" + theme);

                window.MouseMove(maximize.TranslatePoint(new Point(20, 16), window)!.Value, RawInputModifiers.None);
                VisualHarness.Pump(window);
                Save(window, directory, "native-desktop-caption-hover-" + theme);

                maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                VisualHarness.Pump(window);
                Check(
                    window.WindowState == WindowState.Maximized
                        && AutomationProperties.GetName(maximize) == UiText.RestoreWindow,
                    "Maximize updates the restore action");
                maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                VisualHarness.Pump(window);
                Check(window.WindowState == WindowState.Normal, "Restore returns to the normal window");

                minimize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                VisualHarness.Pump(window);
                Check(window.WindowState == WindowState.Minimized, "Minimize changes the window state");

                window.WindowState = WindowState.Normal;
                VisualHarness.Pump(window);
                window.WindowState = WindowState.FullScreen;
                VisualHarness.Pump(window);
                Check(!titleBar.IsVisible, "Fullscreen hides the desktop caption without reserving space");
                window.WindowState = WindowState.Normal;
                VisualHarness.Pump(window);
                Check(titleBar.IsVisible, "Leaving fullscreen restores the caption");

                window.Width = 800;
                VisualHarness.Pump(window);
                Check(
                    titleBar.Bounds.Height == 32 && searchSurface.TranslatePoint(default, window)!.Value.Y >= 32,
                    "Narrow windows keep the compact header below the caption");
                window.Width = 1360;
                VisualHarness.Pump(window);
                Check(titleBar.Bounds.Height == 94, "Widening the window restores the integrated web header");

                var closed = false;
                window.Closed += (_, _) => closed = true;
                close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var started = Environment.TickCount64;
                while (!closed && Environment.TickCount64 - started < 4000)
                {
                    VisualHarness.Pump(window);
                    Thread.Sleep(5);
                }

                Check(closed, "The custom close control preserves application shutdown cleanup");

                using var anonymousFixture = new VisualFixture(VisualState.Anonymous);
                var anonymousView = new MainView(anonymousFixture.Composition);
                var anonymousWindow = new MainWindow(anonymousView);
                anonymousWindow.Show();
                VisualHarness.Pump(anonymousWindow);
                var guest = anonymousView.FindControl<TopBar>("TopBar")!.FindControl<Button>("GuestAccountButton")!;
                Check(guest.IsEffectivelyVisible, "Signed-out users retain the sign-in action in the integrated header");
                Save(anonymousWindow, directory, "native-desktop-window-guest-" + theme);

                var accountRequested = false;
                anonymousView.FindControl<TopBar>("TopBar")!.RouteRequested += destination =>
                    accountRequested = destination == Musify.Native.Core.Services.Navigation.NativeRoute.Account;
                guest.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                VisualHarness.Pump(anonymousWindow);
                Check(accountRequested, "The integrated sign-in action retains the existing account workflow");

                anonymousWindow.Close();
                var closeStarted = Environment.TickCount64;
                while (anonymousWindow.IsVisible && Environment.TickCount64 - closeStarted < 4000)
                {
                    VisualHarness.Pump(anonymousWindow);
                    Thread.Sleep(5);
                }
            }

            CheckPlatformLimits(ViewportLimits.Desktop, windowWidth: 800, ViewportClasses.WideClass);
            CheckPlatformLimits(ViewportLimits.Mobile, windowWidth: 1360, ViewportClasses.CompactClass);
            CheckPlatformLimits(ViewportLimits.Unlimited, windowWidth: 800, ViewportClasses.CompactClass);
            CheckPlatformLimits(ViewportLimits.Unlimited, windowWidth: 1360, ViewportClasses.WideClass);
            Console.WriteLine("PASS: Desktop caption layout, native drag roles, minimize/maximize/restore and clean shutdown in both themes.");
        }

        static void CheckPlatformLimits(ViewportLimits limits, double windowWidth, string expectedClass)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            ViewportClasses.SetLimits(view, limits);
            var window = new Window { Width = windowWidth, Height = 844, Content = view };
            window.Show();
            VisualHarness.Pump(window);

            Check(
                view.FindControl<Grid>("RootGrid")!.Classes.Contains(expectedClass),
                $"A {windowWidth} px window with {limits} uses {expectedClass}");

            window.Close();
            view.Dispose();
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        static void Save(Window window, string directory, string name)
        {
            VisualHarness.Pump(window);
            using var bitmap = new RenderTargetBitmap(
                new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height),
                new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(Path.Combine(directory, name + ".png"), PngBitmapEncoderOptions.Default);
        }
    }
}
